namespace BackendApi.Messaging
{
    // Routing key: user.created
    public record UserCreatedEvent(
        Guid EventId,
        int UserId,
        string Nome,
        string Email,
        DateTime OccurredAt);

    // Routing key: user.password_reset_requested
    public record PasswordResetRequestedEvent(
        Guid EventId,
        int UserId,
        string Nome,
        string Email,
        string ResetLink,
        DateTime ExpiresAt);
}
