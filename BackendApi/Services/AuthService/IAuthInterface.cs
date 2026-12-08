using BackendApi.Dto;
using BackendApi.Models;

namespace BackendApi.Services.AuthService
{
    public interface IAuthInterface
    {
        Task<Response<UserCriacaoDTO>> Registrar(UserCriacaoDTO UserRegister);
        Task<Response<string>> Login(UserLoginDTO UserLogin);
        Task<Response<string>> EsqueciSenha(ForgotPasswordDTO dto);
        Task<Response<string>> RedefinirSenha(ResetPasswordDTO dto);

    }
}
