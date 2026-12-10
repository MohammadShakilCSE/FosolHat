using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FosolHat.Application.Money.Interfaces;
using FosolHat.Domain.Money;
using FosolHat.Infrastructure.Money.Payments;
using Microsoft.Extensions.Options;
using Xunit;

namespace FosolHat.Infrastructure.Tests.Money;

public class NagadGatewayTests
{
    // Two key pairs, as in real life: Nagad's (we only get the public key) and ours (Nagad gets our public key).
    private readonly RSA _nagadKeys = RSA.Create(2048);
    private readonly RSA _merchantKeys = RSA.Create(2048);

    private NagadGateway CreateGateway(RoutingHandler handler)
    {
        var settings = new PaymentGatewaySettings
        {
            Nagad = new NagadSettings
            {
                Mode = PaymentModes.Live,
                BaseUrl = "http://sandbox.mynagad.com:10080/remote-payment-gateway-1.0",
                MerchantId = "683002007104225",
                MerchantPrivateKey = Convert.ToBase64String(_merchantKeys.ExportPkcs8PrivateKey()),
                NagadPublicKey = _nagadKeys.ExportSubjectPublicKeyInfoPem(),
            },
        };
        return new NagadGateway(new HttpClient(handler), Options.Create(settings), TimeProvider.System);
    }

    // What Nagad does with our requests: decrypt with its private key, and check our signature.
    private JsonElement ReadSensitiveData(string body)
    {
        using var document = JsonDocument.Parse(body);
        var encrypted = Convert.FromBase64String(document.RootElement.GetProperty("sensitiveData").GetString()!);
        var signature = Convert.FromBase64String(document.RootElement.GetProperty("signature").GetString()!);

        var plain = _nagadKeys.Decrypt(encrypted, RSAEncryptionPadding.Pkcs1);
        Assert.True(_merchantKeys.VerifyData(plain, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));

        using var data = JsonDocument.Parse(plain);
        return data.RootElement.Clone();
    }

    private RoutingHandler FakeNagad(Guid topUpId, string verifyStatus = "Success", string verifyAmount = "500.00")
    {
        return new RoutingHandler((request, body) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.Contains("/check-out/initialize/"))
            {
                var data = ReadSensitiveData(body);
                Assert.Equal(NagadGateway.OrderId(topUpId), data.GetProperty("orderId").GetString());

                var answer = Encoding.UTF8.GetBytes("""{"paymentReferenceId":"NREF1","challenge":"nagad-challenge"}""");
                var encrypted = _merchantKeys.Encrypt(answer, RSAEncryptionPadding.Pkcs1);
                var signature = _nagadKeys.SignData(answer, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                return JsonSerializer.Serialize(new { sensitiveData = Convert.ToBase64String(encrypted), signature = Convert.ToBase64String(signature) });
            }

            if (path.Contains("/check-out/complete/NREF1"))
            {
                var data = ReadSensitiveData(body);
                Assert.Equal("500.00", data.GetProperty("amount").GetString());
                Assert.Equal("nagad-challenge", data.GetProperty("challenge").GetString());
                Assert.Contains("\"merchantCallbackURL\":\"https://fosolhat.com/wallet/top-up", body);
                return """{"status":"Success","callBackUrl":"https://sandbox.mynagad.com/pay/NREF1"}""";
            }

            Assert.Contains("/verify/payment/NREF1", path);
            return $$"""{"status":"{{verifyStatus}}","amount":"{{verifyAmount}}","issuerPaymentRefNo":"NG77","orderId":"{{NagadGateway.OrderId(topUpId)}}"}""";
        });
    }

    private static OnlineTopUp PendingTopUp()
    {
        var topUp = new OnlineTopUp(Guid.NewGuid(), Guid.NewGuid(), PaymentProvider.Nagad, 500, DateTimeOffset.UtcNow);
        topUp.SetProviderPaymentId("NREF1");
        return topUp;
    }

    [Fact]
    public async Task Start_initializes_and_completes_with_encrypted_signed_data()
    {
        var topUpId = Guid.NewGuid();
        var handler = FakeNagad(topUpId);

        var result = await CreateGateway(handler).StartAsync(
            new PaymentStartRequest(topUpId, 500, "https://fosolhat.com/wallet/top-up?id=" + topUpId), TestContext.Current.CancellationToken);

        Assert.Equal("NREF1", result.ProviderPaymentId);
        Assert.Equal("https://sandbox.mynagad.com/pay/NREF1", result.RedirectUrl);
        Assert.Equal("v-0.2.0", handler.Requests[0].Request.Headers.GetValues("X-KM-Api-Version").Single());
    }

    [Fact]
    public async Task Start_refuses_an_answer_not_signed_by_nagad()
    {
        var topUpId = Guid.NewGuid();
        var impostor = RSA.Create(2048);
        var handler = new RoutingHandler((_, _) =>
        {
            var answer = Encoding.UTF8.GetBytes("""{"paymentReferenceId":"NREF1","challenge":"x"}""");
            var encrypted = _merchantKeys.Encrypt(answer, RSAEncryptionPadding.Pkcs1);
            var signature = impostor.SignData(answer, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            return JsonSerializer.Serialize(new { sensitiveData = Convert.ToBase64String(encrypted), signature = Convert.ToBase64String(signature) });
        });

        await Assert.ThrowsAsync<PaymentGatewayException>(() => CreateGateway(handler).StartAsync(
            new PaymentStartRequest(topUpId, 500, "https://fosolhat.com/wallet/top-up?id=" + topUpId), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Check_trusts_nagads_verify_not_the_address()
    {
        var topUp = PendingTopUp();

        var result = await CreateGateway(FakeNagad(topUp.Id, verifyStatus: "Aborted")).CheckAsync(topUp, "Success", TestContext.Current.CancellationToken);

        Assert.Equal(PaymentOutcome.Cancelled, result.Outcome);
    }

    [Fact]
    public async Task Check_returns_the_paid_amount_and_transaction()
    {
        var topUp = PendingTopUp();

        var result = await CreateGateway(FakeNagad(topUp.Id)).CheckAsync(topUp, null, TestContext.Current.CancellationToken);

        Assert.Equal(PaymentOutcome.Paid, result.Outcome);
        Assert.Equal("NG77", result.TransactionId);
        Assert.Equal(500, result.PaidAmount);
    }

    [Fact]
    public async Task Check_refuses_a_payment_for_another_order()
    {
        var topUp = PendingTopUp();

        await Assert.ThrowsAsync<PaymentGatewayException>(
            () => CreateGateway(FakeNagad(Guid.NewGuid())).CheckAsync(topUp, null, TestContext.Current.CancellationToken));
    }
}
