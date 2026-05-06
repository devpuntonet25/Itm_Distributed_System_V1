namespace Itm.Inventory.Api.Dtos;
    // Este record representa un item de inventario con su ID de producto, cantidad en stock y SKU.
    // El modificador 'record' se utiliza para crear un tipo de dato inmutable que es ideal para transferir datos entre capas de la aplicación.
    // Inmutable significa que una vez creado un objeto de este tipo, sus propiedades no pueden ser modificadas, lo que ayuda a evitar errores y facilita el mantenimiento del código.
public record InventoryItemDto(int ProductId, int Stock, string Sku)
{
    public int Stock { get; set; } = Stock; // Esto permite que la propiedad Stock sea mutable, lo que es necesario para poder actualizar el stock cuando se realicen reservas de inventario.
}
