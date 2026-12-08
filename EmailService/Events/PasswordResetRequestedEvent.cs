namespace EmailService.Events;

// Routing key: user.password_reset_requested
public record PasswordResetRequestedEvent(
    Guid EventId,
    int UserId,
    string Nome,
    string Email,
    string ResetLink,
    DateTime ExpiresAt);
