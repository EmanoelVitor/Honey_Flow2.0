using System.ComponentModel.DataAnnotations;

namespace BackendApi.Dto
{
    public class ResetPasswordDTO
    {
        [Required(ErrorMessage = "O token é obrigatório.")]
        public required string Token { get; set; }

        [Required(ErrorMessage = "A nova senha é obrigatória.")]
        [MinLength(6, ErrorMessage = "A senha deve ter pelo menos 6 caracteres.")]
        public required string NewPassword { get; set; }
    }
}
