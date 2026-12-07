using Microsoft.EntityFrameworkCore;
using BackendApi.Dto;
using BackendApi.Models;
using BackendApi.Services.SenhaService;
using BackendApi.Data;
using BackendApi.Messaging;
using System.Security.Cryptography;
using System.Text;

namespace BackendApi.Services.AuthService
{
    public class AuthService : IAuthInterface
    {
        private readonly AppDbContext _context;
        private readonly ISenhaInterface _senhaInterface;
        private readonly IEventPublisher _events;
        private readonly IConfiguration _config;
        private readonly ILogger<AuthService> _logger;

        public AuthService(
            AppDbContext context,
            ISenhaInterface senhaInterface,
            IEventPublisher events,
            IConfiguration config,
            ILogger<AuthService> logger)
        {
            _context = context;
            _senhaInterface = senhaInterface;
            _events = events;
            _config = config;
            _logger = logger;
        }
        

        public async Task<Response<UserCriacaoDTO>> Registrar(UserCriacaoDTO userRegister)
        {
            Response<UserCriacaoDTO> response = new Response<UserCriacaoDTO>();
            try
            {
                if (!VerificaCpfJaExiste(userRegister))
                {
                    response.Dados = null;
                    response.Status = false;
                    response.Mensage = "Cpf ou Email ja cadastrado!";
                    return response;
                }

                _senhaInterface.CriarSenhaHash(userRegister.Password, out byte[] senhaHash, out byte[] senhaSalt);
                User User = new User
                {
                    Nome = userRegister.Nome,
                    Cpf = userRegister.Cpf,
                    Celular = userRegister.Celular,
                    Email = userRegister.Email,
                    PasswordHash = senhaHash,
                    PasswordSalt = senhaSalt,
                    TentativasLogin = 0
                };
                _context.Add(User);
                await _context.SaveChangesAsync();

                // Evento para o EmailService (boas-vindas). Falha ao publicar não derruba o cadastro.
                try
                {
                    await _events.PublishAsync("user.created",
                        new UserCreatedEvent(Guid.NewGuid(), User.Id, User.Nome, User.Email, DateTime.UtcNow));
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Falha ao publicar user.created");
                }

                response.Mensage = "Usuário Cadastrado!";
               
            }
            catch (Exception ex)
            {
                response.Dados = null;
                response.Status = false;
                response.Mensage = ex.Message;
            }
            return response;

        }

       public async Task<Response<string>> Login(UserLoginDTO userLogin)
        {
            Response<string> response = new Response<string>();

            try
            {
                var user = await _context.Users
                    .FirstOrDefaultAsync(u => u.Email == userLogin.Email && u.DeletionDate == null);

                // Mensagem genérica por segurança
                if (user == null)
                {
                    response.Status = false;
                    response.Mensage = "Email ou senha inválidos.";
                    return response;
                }

                // Verifica se está bloqueado
                if (user.LoginBloqueado != null && user.LoginBloqueado > DateTime.Now)
                {
                    response.Status = false;
                    response.Mensage = "Usuário bloqueado. Tente novamente em alguns minutos.";
                    return response;
                }

                // Validação da senha
                if (!_senhaInterface.VerificaSenhaHash(
                    userLogin.Password,
                    user.PasswordHash,
                    user.PasswordSalt))
                {
                    user.TentativasLogin++;

                    if (user.TentativasLogin >= 3)
                    {
                        user.LoginBloqueado = DateTime.Now.AddMinutes(5);
                        user.TentativasLogin = 0;

                        response.Mensage =
                            "Usuário bloqueado por 5 minutos após 3 tentativas inválidas.";
                    }
                    else
                    {
                        response.Mensage = "Email ou senha inválidos.";
                    }

                    response.Status = false;
                    await _context.SaveChangesAsync();
                    return response;
                }

                // Login bem-sucedido
                var token = _senhaInterface.CriarToken(user);

                user.TentativasLogin = 0;
                user.LoginBloqueado = null;

                await _context.SaveChangesAsync();

                response.Status = true;
                response.Mensage = "Login realizado com sucesso!";
                response.Dados = token;
            }
            catch (Exception ex)
            {
                response.Status = false;
                response.Mensage = "Erro ao realizar login.";
                response.Dados = ex.Message;
            }

            return response;
        }



        // ---------------------------------------------------------------------
        // Recuperação de senha
        // ---------------------------------------------------------------------
        public async Task<Response<string>> EsqueciSenha(ForgotPasswordDTO dto)
        {
            // Sempre a mesma resposta, exista o e-mail ou não (não revela quem é cadastrado)
            var response = new Response<string>
            {
                Status = true,
                Mensage = "Se o e-mail estiver cadastrado, você receberá as instruções em instantes."
            };

            try
            {
                var user = await _context.Users
                    .FirstOrDefaultAsync(u => u.Email == dto.Email && u.DeletionDate == null);

                if (user == null)
                    return response;

                var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
                user.PasswordResetTokenHash = HashToken(token);
                user.PasswordResetExpiresAt = DateTime.UtcNow.AddHours(1);
                await _context.SaveChangesAsync();

                var frontendUrl = _config["App:FrontendUrl"] ?? "http://localhost:5173";
                var link = $"{frontendUrl}/reset-password?token={token}";

                await _events.PublishAsync("user.password_reset_requested",
                    new PasswordResetRequestedEvent(
                        Guid.NewGuid(), user.Id, user.Nome, user.Email, link, user.PasswordResetExpiresAt.Value));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro no fluxo de recuperação de senha");
            }

            return response;
        }

        public async Task<Response<string>> RedefinirSenha(ResetPasswordDTO dto)
        {
            var response = new Response<string>();

            var hash = HashToken(dto.Token);
            var user = await _context.Users
                .FirstOrDefaultAsync(u => u.PasswordResetTokenHash == hash && u.DeletionDate == null);

            if (user == null || user.PasswordResetExpiresAt == null || user.PasswordResetExpiresAt < DateTime.UtcNow)
            {
                response.Status = false;
                response.Mensage = "Link inválido ou expirado. Solicite uma nova recuperação de senha.";
                return response;
            }

            _senhaInterface.CriarSenhaHash(dto.NewPassword, out byte[] senhaHash, out byte[] senhaSalt);
            user.PasswordHash = senhaHash;
            user.PasswordSalt = senhaSalt;

            // Token de uso único + desbloqueia a conta
            user.PasswordResetTokenHash = null;
            user.PasswordResetExpiresAt = null;
            user.TentativasLogin = 0;
            user.LoginBloqueado = null;

            await _context.SaveChangesAsync();

            response.Status = true;
            response.Mensage = "Senha redefinida com sucesso!";
            return response;
        }

        private static string HashToken(string token) =>
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

          public bool VerificaCpfJaExiste(UserCriacaoDTO userRegister)
        {
            var user = _context.Users.FirstOrDefault(User => User.Cpf == userRegister.Cpf || User.Email == userRegister.Email);
            return user == null ? true : false;
        }
    }
}
