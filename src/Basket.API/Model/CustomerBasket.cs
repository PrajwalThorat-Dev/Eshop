using System.ComponentModel.DataAnnotations;

namespace eShop.Basket.API.Model;

public class CustomerBasket : IValidatableObject
{
    public string BuyerId { get; set; }

    public List<BasketItem> Items { get; set; } = [];

    public CustomerBasket() { }

    public CustomerBasket(string customerId)
    {
        BuyerId = customerId;
    }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Items.Any(item => item.Quantity < 1))
        {
            yield return new ValidationResult("Basket quantities must be greater than zero", [nameof(Items)]);
        }

        var totalQuantity = Items.Sum(item => item.Quantity);
        if (totalQuantity > 100)
        {
            yield return new ValidationResult("A basket cannot contain more than 100 items", [nameof(Items)]);
        }
    }
}
