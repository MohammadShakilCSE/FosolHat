using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FosolHat.Application.Money.Interfaces;
using FosolHat.Domain.Money;
using Microsoft.Extensions.Options;

namespace FosolHat.Infrastructure.Money.Payments;

/// <summary>
/// Nagad online payment. How a payment goes:
/// 1. StartAsync, "initialize": we send our merchant id, the order id, the time and a random challenge,
///    encrypted with Nagad's public key and signed with our private key. Nagad answers (encrypted for us) with a
///    paymentReferenceId and its own challenge.
/// 2. StartAsync, "complete": we send the amount and Nagad's challenge the same way; Nagad answers with its page (callBackUrl).
/// 3. The buyer pays and Nagad sends them back to our website with payment_ref_id and status.
/// 4. CheckAsync, "verify": we ask Nagad for the payment's status. Only this answer counts, never the address.
/// </summary>
public class NagadGateway : IPaymentGateway
{
    private readonly HttpClient _httpClient;
    private readonly NagadSettings _settings;
    private readonly TimeProvider _timeProvider;

    public NagadGateway(HttpClient httpClient, IOptions<PaymentGatewaySettings> settings, TimeProvider timeProvider)
    {
        _httpClient = httpClient;
        _settings = settings.Value.Nagad;
        _timeProvider = timeProvider;
    }

    public PaymentProvider Provider => PaymentProvider.Nagad;

    /// <summary>Nagad's order id: at most 20 letters and digits, so the first 20 characters of our id (unique: they start with the time).</summary>
    public static string OrderId(Guid topUpId)
    {
        return topUpId.ToString("N")[..20];
    }

    public async Task<PaymentStartResult> StartAsync(PaymentStartRequest request, CancellationToken cancellationToken)
    {
        var orderId = OrderId(request.TopUpId);

        // Bangladesh time (UTC+6, no daylight saving), as Nagad expects.
        var dateTime = _timeProvider.GetUtcNow().ToOffset(TimeSpan.FromHours(6)).ToString("yyyyMMddHHmmss");

        // ---- 1. Initialize ----
        var initializeData = JsonSerializer.Serialize(new
        {
            merchantId = _settings.MerchantId,
            datetime = dateTime,
            orderId,
            challenge = RandomChallenge(),
        });

        var initializeBody = new Dictionary<string, string>
        {
            ["dateTime"] = dateTime,
            ["sensitiveData"] = EncryptForNagad(initializeData),
            ["signature"] = Sign(initializeData),
        };
        if (_settings.MerchantNumber != "")
        {
            initializeBody["accountNumber"] = _settings.MerchantNumber;
        }

        var initializeUrl = $"{BaseUrl}/api/dfs/check-out/initialize/{_settings.MerchantId}/{orderId}?locale=EN";
        var initialized = await PostAsync(initializeUrl, initializeBody, "initialize", cancellationToken);

        var encryptedAnswer = JsonValues.GetString(initialized, "sensitiveData");
        var answerSignature = JsonValues.GetString(initialized, "signature");
        if (encryptedAnswer == null || answerSignature == null)
        {
            throw new PaymentGatewayException($"Nagad initialize: {ErrorMessage(initialized)}.");
        }

        var answerData = DecryptFromNagad(encryptedAnswer);
        if (!IsSignedByNagad(answerData, answerSignature))
        {
            throw new PaymentGatewayException("Nagad initialize: the answer's signature is not Nagad's.");
        }

        using var answerDocument = JsonDocument.Parse(answerData);
        var paymentReferenceId = JsonValues.GetString(answerDocument.RootElement, "paymentReferenceId");
        var nagadChallenge = JsonValues.GetString(answerDocument.RootElement, "challenge");
        if (paymentReferenceId == null || nagadChallenge == null)
        {
            throw new PaymentGatewayException("Nagad initialize: no paymentReferenceId or challenge in the answer.");
        }

        // ---- 2. Complete (the order details) ----
        var orderData = JsonSerializer.Serialize(new
        {
            merchantId = _settings.MerchantId,
            orderId,
            currencyCode = "050", // BDT
            amount = JsonValues.Amount(request.Amount),
            challenge = nagadChallenge,
        });

        var completeBody = new
        {
            sensitiveData = EncryptForNagad(orderData),
            signature = Sign(orderData),
            merchantCallbackURL = request.ReturnUrl,
            additionalMerchantInfo = new { topUpId = request.TopUpId },
        };

        var completed = await PostAsync($"{BaseUrl}/api/dfs/check-out/complete/{paymentReferenceId}", completeBody, "complete", cancellationToken);
        var callBackUrl = JsonValues.GetString(completed, "callBackUrl");
        if (JsonValues.GetString(completed, "status") != "Success" || callBackUrl == null)
        {
            throw new PaymentGatewayException($"Nagad complete: {ErrorMessage(completed)}.");
        }

        return new PaymentStartResult(paymentReferenceId, callBackUrl);
    }

    public async Task<PaymentCheckResult> CheckAsync(OnlineTopUp topUp, string? returnedStatus, CancellationToken cancellationToken)
    {
        // Whatever the address says, Nagad's own answer decides (someone could type "status=Success" by hand).
        var url = $"{BaseUrl}/api/dfs/verify/payment/{topUp.ProviderPaymentId}";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        AddNagadHeaders(request);
        var answer = await SendAsync(request, "verify", cancellationToken);

        var orderId = JsonValues.GetString(answer, "orderId");
        if (orderId != null && orderId != OrderId(topUp.Id))
        {
            throw new PaymentGatewayException("Nagad verify: the payment belongs to another order.");
        }

        var status = JsonValues.GetString(answer, "status");
        if (status == "Success")
        {
            var transactionId = JsonValues.GetString(answer, "issuerPaymentRefNo") ?? topUp.ProviderPaymentId!;
            return PaymentCheckResult.Paid(transactionId, JsonValues.GetDecimal(answer, "amount") ?? 0);
        }

        if (status == "Aborted" || status == "Cancelled")
        {
            return PaymentCheckResult.Cancelled();
        }

        if (status == "Failed" || status == "Rejected" || status == "OrderExpired")
        {
            return PaymentCheckResult.Failed($"Nagad: payment {status}.");
        }

        // Initiated, Ready, InProgress, ... : the buyer hasn't finished yet.
        return PaymentCheckResult.StillPending();
    }

    private string BaseUrl => _settings.BaseUrl.TrimEnd('/');

    private async Task<JsonElement> PostAsync(string url, object body, string what, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        AddNagadHeaders(request);
        request.Content = JsonContent.Create(body);
        return await SendAsync(request, what, cancellationToken);
    }

    private void AddNagadHeaders(HttpRequestMessage request)
    {
        request.Headers.Add("X-KM-Api-Version", "v-0.2.0");
        request.Headers.Add("X-KM-IP-V4", _settings.ServerIp);
        request.Headers.Add("X-KM-Client-Type", "PC_WEB");
    }

    private async Task<JsonElement> SendAsync(HttpRequestMessage request, string what, CancellationToken cancellationToken)
    {
        using var response = await _httpClient.SendAsync(request, cancellationToken);
        var text = await response.Content.ReadAsStringAsync(cancellationToken);

        JsonElement answer;
        try
        {
            using var document = JsonDocument.Parse(text);
            answer = document.RootElement.Clone();
        }
        catch (JsonException)
        {
            throw new PaymentGatewayException($"Nagad {what}: HTTP {(int)response.StatusCode}, the answer is not JSON.");
        }

        if (!response.IsSuccessStatusCode)
        {
            throw new PaymentGatewayException($"Nagad {what}: HTTP {(int)response.StatusCode} {ErrorMessage(answer)}.");
        }

        return answer;
    }

    private static string ErrorMessage(JsonElement answer)
    {
        return JsonValues.GetString(answer, "message") ?? JsonValues.GetString(answer, "reason") ?? "unexpected answer";
    }

    // ---- RSA: Nagad's public key encrypts what we send; our private key signs it and decrypts Nagad's answers. ----

    private string EncryptForNagad(string text)
    {
        using var nagadKey = LoadPublicKey(_settings.NagadPublicKey);
        var encrypted = nagadKey.Encrypt(Encoding.UTF8.GetBytes(text), RSAEncryptionPadding.Pkcs1);
        return Convert.ToBase64String(encrypted);
    }

    private string Sign(string text)
    {
        using var merchantKey = LoadPrivateKey(_settings.MerchantPrivateKey);
        var signature = merchantKey.SignData(Encoding.UTF8.GetBytes(text), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return Convert.ToBase64String(signature);
    }

    private string DecryptFromNagad(string base64)
    {
        using var merchantKey = LoadPrivateKey(_settings.MerchantPrivateKey);
        var decrypted = merchantKey.Decrypt(Convert.FromBase64String(base64), RSAEncryptionPadding.Pkcs1);
        return Encoding.UTF8.GetString(decrypted);
    }

    private bool IsSignedByNagad(string text, string base64Signature)
    {
        using var nagadKey = LoadPublicKey(_settings.NagadPublicKey);
        return nagadKey.VerifyData(
            Encoding.UTF8.GetBytes(text), Convert.FromBase64String(base64Signature), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
    }

    // Keys come either as PEM ("-----BEGIN ...") or as the bare base64 that Nagad's portal shows.
    private static RSA LoadPublicKey(string key)
    {
        var rsa = RSA.Create();
        if (key.Contains("-----BEGIN"))
        {
            rsa.ImportFromPem(key);
        }
        else
        {
            rsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(key), out _);
        }

        return rsa;
    }

    private static RSA LoadPrivateKey(string key)
    {
        var rsa = RSA.Create();
        if (key.Contains("-----BEGIN"))
        {
            rsa.ImportFromPem(key);
        }
        else
        {
            rsa.ImportPkcs8PrivateKey(Convert.FromBase64String(key), out _);
        }

        return rsa;
    }

    private static string RandomChallenge()
    {
        return Convert.ToHexString(RandomNumberGenerator.GetBytes(20)).ToLowerInvariant();
    }
}
