using System.ComponentModel.DataAnnotations;

namespace BackendApi.Dto
{
    public class ForgotPasswordDTO
    {
        [Required(ErrorMessage = "O campo Email é obrigatório.")]
        [EmailAddress(ErrorMessage = "Email inválido.")]
        public required string Email { get; set; }
    }
}
