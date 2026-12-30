# Backend Entity Class Diagram

The diagram shows the domain entities mapped by `ApplicationDbContext`. Association labels identify the foreign key on the dependent entity.

```mermaid
classDiagram
    class User {
        +Guid Id
        +string Username
        +string Email
        +UserRole Role
        +string? Phone
        +string PasswordHash
        +DateTime CreatedAt
    }
    class Cart {
        +Guid Id
        +Guid UserId
        +DateTime UpdatedAt
    }
    class CartItem {
        +Guid Id
        +Guid CartId
        +Guid ProductId
        +int Quantity
    }
    class Order {
        +Guid Id
        +Guid UserId
        +decimal TotalAmount
        +OrderStatus Status
        +DateTime CreatedAt
    }
    class OrderItem {
        +Guid Id
        +Guid OrderId
        +Guid ProductId
        +int Quantity
        +decimal PriceAtPurchase
    }
    class ProductCategory {
        +Guid Id
        +string Name
    }
    class Product {
        +Guid Id
        +Guid CategoryId
        +string Name
        +string Description
        +decimal Price
        +int Stock
        +bool IsActive
    }
    class ProductImage {
        +Guid Id
        +Guid ProductId
        +string Url
        +string AltText
    }

    User "1" -- "0..1" Cart : Cart.UserId
    User "1" -- "0..*" Order : Order.UserId
    Cart "1" -- "0..*" CartItem : CartItem.CartId
    CartItem "0..*" -- "1" Product : CartItem.ProductId
    Order "1" -- "0..*" OrderItem : OrderItem.OrderId
    OrderItem "0..*" -- "1" Product : OrderItem.ProductId
    Product "0..*" -- "1" ProductCategory : Product.CategoryId
    Product "1" -- "1" ProductImage : ProductImage.ProductId
```

`1` means exactly one is required, `0..1` means zero or one, and `0..*` means zero or more. Each dependent requires exactly one principal.

EF Core marks `Product.Image` as required. PostgreSQL allows a product row to have zero images. The unique, non-null `ProductImage.ProductId` requires each image to reference one product and limits each product to at most one image.

The diagram follows the [domain entities](../../api/NovaKart.Domain/Entities), [EF Core configurations](../../api/NovaKart.Infraestructure/Configurations), and [EF Core model snapshot](../../api/NovaKart.Infraestructure/Persistence/Migrations/ApplicationDbContextModelSnapshot.cs).
