namespace Itm.Shared.Events;

// Usamos 'record' porque los eventos son inmutables por naturaleza
// Lo que pasó pasó, no podemos permitir que alguien cambie un evento después de que ha ocurrido, eso sería como reescribir la historia
public record OrderCreatedEvent(
    Guid OrderId,
    int ProductId,
    string CustomerEmail,
    decimal TotalAmount
);