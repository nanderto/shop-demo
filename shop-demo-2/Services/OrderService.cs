using ShopDemo.Data;
using ShopDemo.Models;

namespace ShopDemo.Services
{
    /// <summary>
    /// Owns the checkout rules: valid details, never oversell (whole cart,
    /// all-or-nothing), find-or-create the customer, snapshot the order.
    /// Knows only repository interfaces — unit tests need no database.
    /// </summary>
    public class OrderService
    {
        private readonly IProductRepository _products;
        private readonly ICustomerRepository _customers;
        private readonly IOrderRepository _orders;

        public OrderService(IProductRepository products, ICustomerRepository customers, IOrderRepository orders)
        {
            _products = products;
            _customers = customers;
            _orders = orders;
        }

        public Task<Order?> GetOrderAsync(int id) => _orders.GetByIdAsync(id);

        public async Task<Order> CheckoutAsync(Cart cart, CheckoutDetails details)
        {
            if (!cart.Items.Any())
            {
                throw new InvalidOperationException("The cart is empty.");
            }

            if (string.IsNullOrWhiteSpace(details.Name))
            {
                throw new ArgumentException("Name is required.", nameof(details));
            }

            if (string.IsNullOrWhiteSpace(details.Email))
            {
                throw new ArgumentException("Email is required.", nameof(details));
            }

            if (!details.DeliveryAddress.IsComplete)
            {
                throw new ArgumentException("Delivery address is incomplete.", nameof(details));
            }

            if (!details.BillingAddress.IsComplete)
            {
                throw new ArgumentException("Billing address is incomplete.", nameof(details));
            }

            // Never oversell — check every line BEFORE writing anything,
            // so a shortage on the last line can't leave earlier lines sold.
            var lines = new List<(Product Product, CartItem Item)>();
            foreach (var item in cart.Items)
            {
                var product = await _products.GetByIdAsync(item.ProductId)
                    ?? throw new InvalidOperationException($"'{item.Name}' is no longer available.");

                if (product.StockQty < item.Quantity)
                {
                    throw new InvalidOperationException(
                        $"Only {product.StockQty} of '{product.Name}' left.");
                }

                lines.Add((product, item));
            }

            // Repeat customers are recognised by email; new ones are created.
            var customer = await _customers.GetByEmailAsync(details.Email);
            if (customer is null)
            {
                customer = new Customer { Name = details.Name, Email = details.Email };
                await _customers.AddAsync(customer);
            }

            foreach (var (product, item) in lines)
            {
                product.StockQty -= item.Quantity;
                await _products.UpdateAsync(product);
            }

            var order = new Order
            {
                CustomerId = customer.Id,
                CustomerName = details.Name,
                DeliveryAddress = details.DeliveryAddress.ToString(),
                BillingAddress = details.BillingAddress.ToString(),
                Lines = cart.Items.Select(i => new OrderLine
                {
                    ProductId = i.ProductId,
                    ProductName = i.Name,       // snapshot from the cart,
                    UnitPrice = i.UnitPrice,    // priced as it was when added
                    Quantity = i.Quantity
                }).ToList()
            };
            await _orders.AddAsync(order);

            return order;
        }
    }
}
