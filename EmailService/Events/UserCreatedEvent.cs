namespace EmailService.Events;

// Routing key: user.created
public record UserCreatedEvent(
    Guid EventId,
    int UserId,
    string Nome,
    string Email,
    DateTime OccurredAt);
