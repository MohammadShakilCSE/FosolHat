using FosolHat.Application.Money.Interfaces;
using FosolHat.Domain.Money;
using FosolHat.Infrastructure.Money.Payments;
using Microsoft.Extensions.Options;
using Xunit;

namespace FosolHat.Infrastructure.Tests.Money;

public class BkashGatewayTests
{
    private const string BaseUrl = "https://tokenized.sandbox.bka.sh/v1.2.0-beta";

    private static BkashGateway CreateGateway(RoutingHandler handler)
    {
        var settings = new PaymentGatewaySettings
        {
            Bkash = new BkashSettings
            {
                Mode = PaymentModes.Live, BaseUrl = BaseUrl, AppKey = "app-key", AppSecret = "app-secret", Username = "user", Password = "pass",
            },
        };
        return new BkashGateway(new HttpClient(handler), Options.Create(settings), new BkashTokenStore(), TimeProvider.System);
    }

    private static OnlineTopUp PendingTopUp()
    {
        var topUp = new OnlineTopUp(Guid.NewGuid(), Guid.NewGuid(), PaymentProvider.Bkash, 500, DateTimeOffset.UtcNow);
        topUp.SetProviderPaymentId("TR001");
        return topUp;
    }

    // A bKash that grants a token and answers each path with the given JSON.
    private static RoutingHandler FakeBkash(string? execute = null, string? status = null)
    {
        return new RoutingHandler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/token/grant"))
            {
                return """{"statusCode":"0000","id_token":"TOKEN-1","expires_in":3600}""";
            }

            if (path.EndsWith("/checkout/create"))
            {
                return """{"statusCode":"0000","paymentID":"TR001","bkashURL":"https://sandbox.payment.bkash.com/?paymentId=TR001"}""";
            }

            if (path.EndsWith("/checkout/execute"))
            {
                return execute ?? """{"statusCode":"2056","statusMessage":"Invalid Payment State"}""";
            }

            return status ?? """{"statusCode":"0000","transactionStatus":"Initiated"}""";
        });
    }

    [Fact]
    public async Task Start_creates_the_payment_with_a_token_and_returns_bkashs_page()
    {
        var handler = FakeBkash();
        var gateway = CreateGateway(handler);
        var topUpId = Guid.NewGuid();

        var result = await gateway.StartAsync(
            new PaymentStartRequest(topUpId, 1250.5m, "https://fosolhat.com/wallet/top-up?id=" + topUpId), TestContext.Current.CancellationToken);

        Assert.Equal("TR001", result.ProviderPaymentId);
        Assert.Equal("https://sandbox.payment.bkash.com/?paymentId=TR001", result.RedirectUrl);

        var grant = handler.Requests[0];
        Assert.Equal("user", grant.Request.Headers.GetValues("username").Single());
        Assert.Contains("\"app_secret\":\"app-secret\"", grant.Body);

        var create = handler.Requests[1];
        Assert.Equal("TOKEN-1", create.Request.Headers.GetValues("Authorization").Single());
        Assert.Equal("app-key", create.Request.Headers.GetValues("X-APP-Key").Single());
        Assert.Contains("\"amount\":\"1250.50\"", create.Body);
        Assert.Contains("\"intent\":\"sale\"", create.Body);
    }

    [Fact]
    public async Task The_token_is_reused()
    {
        var handler = FakeBkash();
        var gateway = CreateGateway(handler);

        await gateway.StartAsync(new PaymentStartRequest(Guid.NewGuid(), 100, "https://x"), TestContext.Current.CancellationToken);
        await gateway.StartAsync(new PaymentStartRequest(Guid.NewGuid(), 100, "https://x"), TestContext.Current.CancellationToken);

        Assert.Single(handler.Requests, r => r.Request.RequestUri!.AbsolutePath.EndsWith("/token/grant"));
    }

    [Fact]
    public async Task Check_after_success_executes_the_payment()
    {
        var handler = FakeBkash(execute: """{"statusCode":"0000","transactionStatus":"Completed","trxID":"9AB3CD","amount":"500.00"}""");

        var result = await CreateGateway(handler).CheckAsync(PendingTopUp(), "success", TestContext.Current.CancellationToken);

        Assert.Equal(PaymentOutcome.Paid, result.Outcome);
        Assert.Equal("9AB3CD", result.TransactionId);
        Assert.Equal(500, result.PaidAmount);
    }

    [Fact]
    public async Task Check_asks_the_status_when_it_was_executed_before()
    {
        var handler = FakeBkash(status: """{"statusCode":"0000","transactionStatus":"Completed","trxID":"9AB3CD","amount":"500.00"}""");

        var result = await CreateGateway(handler).CheckAsync(PendingTopUp(), null, TestContext.Current.CancellationToken);

        Assert.Equal(PaymentOutcome.Paid, result.Outcome);
        Assert.Contains(handler.Requests, r => r.Request.RequestUri!.AbsolutePath.EndsWith("/payment/status"));
    }

    [Fact]
    public async Task Check_after_cancel_does_not_call_bkash()
    {
        var handler = FakeBkash();

        var result = await CreateGateway(handler).CheckAsync(PendingTopUp(), "cancel", TestContext.Current.CancellationToken);

        Assert.Equal(PaymentOutcome.Cancelled, result.Outcome);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task A_payment_the_buyer_has_not_approved_is_still_pending()
    {
        var handler = FakeBkash();

        var result = await CreateGateway(handler).CheckAsync(PendingTopUp(), null, TestContext.Current.CancellationToken);

        Assert.Equal(PaymentOutcome.Pending, result.Outcome);
    }

    [Fact]
    public async Task A_refused_create_throws()
    {
        var handler = new RoutingHandler((request, _) => request.RequestUri!.AbsolutePath.EndsWith("/token/grant")
            ? """{"statusCode":"0000","id_token":"TOKEN-1","expires_in":3600}"""
            : """{"statusCode":"2001","statusMessage":"Invalid App Key"}""");

        var exception = await Assert.ThrowsAsync<PaymentGatewayException>(() => CreateGateway(handler).StartAsync(
            new PaymentStartRequest(Guid.NewGuid(), 100, "https://x"), TestContext.Current.CancellationToken));

        Assert.Contains("Invalid App Key", exception.Message);
    }
}
