using System.Linq;
using System.Security.Claims;
using Grpc.Core;
using eShop.Basket.API.Repositories;
using eShop.Basket.API.Grpc;
using eShop.Basket.API.Model;
using eShop.Basket.UnitTests.Helpers;
using Microsoft.Extensions.Logging.Abstractions;
using BasketItem = eShop.Basket.API.Model.BasketItem;

namespace eShop.Basket.UnitTests;

[TestClass]
public class BasketServiceTests
{
    public TestContext TestContext { get; set; }

    [TestMethod]
    public async Task GetBasketReturnsEmptyForNoUser()
    {
        var mockRepository = Substitute.For<IBasketRepository>();
        var service = new BasketService(mockRepository, NullLogger<BasketService>.Instance);
        var serverCallContext = TestServerCallContext.Create(cancellationToken: TestContext.CancellationToken);
        serverCallContext.SetUserState("__HttpContext", new DefaultHttpContext());

        var response = await service.GetBasket(new GetBasketRequest(), serverCallContext);

        Assert.IsInstanceOfType<CustomerBasketResponse>(response);
        Assert.IsEmpty(response.Items);
    }

    [TestMethod]
    public async Task GetBasketReturnsItemsForValidUserId()
    {
        var mockRepository = Substitute.For<IBasketRepository>();
        List<BasketItem> items = [new BasketItem { Id = "some-id" }];
        mockRepository.GetBasketAsync("1").Returns(Task.FromResult(new CustomerBasket { BuyerId = "1", Items = items }));
        var service = new BasketService(mockRepository, NullLogger<BasketService>.Instance);
        var serverCallContext = TestServerCallContext.Create(cancellationToken: TestContext.CancellationToken);
        var httpContext = new DefaultHttpContext();
        httpContext.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "1")]));
        serverCallContext.SetUserState("__HttpContext", httpContext);

        var response = await service.GetBasket(new GetBasketRequest(), serverCallContext);

        Assert.IsInstanceOfType<CustomerBasketResponse>(response);
        Assert.HasCount(1, response.Items);
    }

    [TestMethod]
    public async Task GetBasketReturnsEmptyForInvalidUserId()
    {
        var mockRepository = Substitute.For<IBasketRepository>();
        List<BasketItem> items = [new BasketItem { Id = "some-id" }];
        mockRepository.GetBasketAsync("1").Returns(Task.FromResult(new CustomerBasket { BuyerId = "1", Items = items }));
        var service = new BasketService(mockRepository, NullLogger<BasketService>.Instance);
        var serverCallContext = TestServerCallContext.Create(cancellationToken: TestContext.CancellationToken);
        var httpContext = new DefaultHttpContext();
        serverCallContext.SetUserState("__HttpContext", httpContext);

        var response = await service.GetBasket(new GetBasketRequest(), serverCallContext);

        Assert.IsInstanceOfType<CustomerBasketResponse>(response);
        Assert.IsEmpty(response.Items);
    }

    [TestMethod]
    public async Task UpdateBasketRejectsNegativeQuantity()
    {
        var mockRepository = Substitute.For<IBasketRepository>();
        var service = new BasketService(mockRepository, NullLogger<BasketService>.Instance);

        var ex = await Assert.ThrowsExactlyAsync<RpcException>(() => service.UpdateBasket(CreateUpdateRequest((1, -1)), CreateAuthenticatedContext()));

        Assert.AreEqual(StatusCode.InvalidArgument, ex.StatusCode);
        Assert.Contains("product(s) 1", ex.Status.Detail);
        Assert.Contains("at least 1", ex.Status.Detail);
        await mockRepository.DidNotReceive().UpdateBasketAsync(Arg.Any<CustomerBasket>());
    }

    [TestMethod]
    public async Task UpdateBasketRejectsZeroQuantity()
    {
        var mockRepository = Substitute.For<IBasketRepository>();
        var service = new BasketService(mockRepository, NullLogger<BasketService>.Instance);

        var ex = await Assert.ThrowsExactlyAsync<RpcException>(() => service.UpdateBasket(CreateUpdateRequest((1, 0)), CreateAuthenticatedContext()));

        Assert.AreEqual(StatusCode.InvalidArgument, ex.StatusCode);
        await mockRepository.DidNotReceive().UpdateBasketAsync(Arg.Any<CustomerBasket>());
    }

    [TestMethod]
    public async Task UpdateBasketRejectsTotalQuantityAbove100()
    {
        var mockRepository = Substitute.For<IBasketRepository>();
        mockRepository.UpdateBasketAsync(Arg.Any<CustomerBasket>()).Returns(call => call.Arg<CustomerBasket>());
        var service = new BasketService(mockRepository, NullLogger<BasketService>.Instance);

        var ex = await Assert.ThrowsExactlyAsync<RpcException>(() => service.UpdateBasket(CreateUpdateRequest((1, 60), (2, 41)), CreateAuthenticatedContext()));

        Assert.AreEqual(StatusCode.InvalidArgument, ex.StatusCode);
        Assert.Contains("at most 100", ex.Status.Detail);
        await mockRepository.DidNotReceive().UpdateBasketAsync(Arg.Any<CustomerBasket>());
    }

    [TestMethod]
    public async Task UpdateBasketAcceptsTotalQuantityOf100()
    {
        var mockRepository = Substitute.For<IBasketRepository>();
        mockRepository.UpdateBasketAsync(Arg.Any<CustomerBasket>()).Returns(call => call.Arg<CustomerBasket>());
        var service = new BasketService(mockRepository, NullLogger<BasketService>.Instance);

        var response = await service.UpdateBasket(CreateUpdateRequest((1, 50), (2, 50)), CreateAuthenticatedContext());

        await mockRepository.Received(1).UpdateBasketAsync(Arg.Is<CustomerBasket>(b => b.BuyerId == "1" && b.Items.Count == 2 && b.Items.Sum(i => i.Quantity) == 100));
        Assert.HasCount(2, response.Items);
        Assert.AreEqual(50, response.Items[0].Quantity);
        Assert.AreEqual(50, response.Items[1].Quantity);
    }

    private TestServerCallContext CreateAuthenticatedContext()
    {
        var serverCallContext = TestServerCallContext.Create(cancellationToken: TestContext.CancellationToken);
        var httpContext = new DefaultHttpContext();
        httpContext.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "1")]));
        serverCallContext.SetUserState("__HttpContext", httpContext);
        return serverCallContext;
    }

    private static UpdateBasketRequest CreateUpdateRequest(params (int ProductId, int Quantity)[] items)
    {
        var request = new UpdateBasketRequest();
        foreach (var (productId, quantity) in items)
        {
            request.Items.Add(new eShop.Basket.API.Grpc.BasketItem { ProductId = productId, Quantity = quantity });
        }

        return request;
    }
}
