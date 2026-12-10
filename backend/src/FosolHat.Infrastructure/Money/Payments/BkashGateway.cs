using System.Net.Http.Json;
using System.Text.Json;
using FosolHat.Application.Money.Interfaces;
using FosolHat.Domain.Money;
using Microsoft.Extensions.Options;

namespace FosolHat.Infrastructure.Money.Payments;

/// <summary>
/// bKash tokenized checkout (https://developer.bka.sh). How a payment goes:
/// 1. StartAsync: "create" a payment; bKash returns its page (bkashURL), where the buyer enters their number, code and PIN.
/// 2. bKash sends the buyer back to our website with ?paymentID=...&amp;status=success|failure|cancel.
/// 3. CheckAsync: "execute" the payment. Only then is the money taken; a payment nobody executes is never charged.
///    If execute doesn't say Completed (e.g. it was already executed), "payment/status" tells us where it is.
/// </summary>
public class BkashGateway : IPaymentGateway
{
    // bKash's "it worked" code.
    private const string SuccessCode = "0000";

    private readonly HttpClient _httpClient;
    private readonly BkashSettings _settings;
    private readonly BkashTokenStore _tokenStore;
    private readonly TimeProvider _timeProvider;

    public BkashGateway(HttpClient httpClient, IOptions<PaymentGatewaySettings> settings, BkashTokenStore tokenStore, TimeProvider timeProvider)
    {
        _httpClient = httpClient;
        _settings = settings.Value.Bkash;
        _tokenStore = tokenStore;
        _timeProvider = timeProvider;
    }

    public PaymentProvider Provider => PaymentProvider.Bkash;

    public async Task<PaymentStartResult> StartAsync(PaymentStartRequest request, CancellationToken cancellationToken)
    {
        var body = new
        {
            mode = "0011", // checkout without saving the buyer's wallet
            payerReference = "FosolHat",
            callbackURL = request.ReturnUrl,
            amount = JsonValues.Amount(request.Amount),
            currency = "BDT",
            intent = "sale",
            merchantInvoiceNumber = request.TopUpId.ToString("N"),
        };

        var answer = await PostAsync("/tokenized/checkout/create", body, cancellationToken);
        CheckSuccess(answer, "create");

        var paymentId = JsonValues.GetString(answer, "paymentID");
        var bkashUrl = JsonValues.GetString(answer, "bkashURL");
        if (paymentId == null || bkashUrl == null)
        {
            throw new PaymentGatewayException("bKash create: no paymentID or bkashURL in the answer.");
        }

        return new PaymentStartResult(paymentId, bkashUrl);
    }

    public async Task<PaymentCheckResult> CheckAsync(OnlineTopUp topUp, string? returnedStatus, CancellationToken cancellationToken)
    {
        // With cancel or failure the buyer didn't approve anything, and since we don't execute, no money is taken.
        if (returnedStatus == "cancel")
        {
            return PaymentCheckResult.Cancelled();
        }

        if (returnedStatus == "failure")
        {
            return PaymentCheckResult.Failed("bKash: the payment failed on bKash's page.");
        }

        var paymentId = topUp.ProviderPaymentId!;

        // "success", or the job asking (the buyer may have approved and then closed the browser): try to execute.
        var executed = await PostAsync("/tokenized/checkout/execute", new { paymentID = paymentId }, cancellationToken);
        if (JsonValues.GetString(executed, "statusCode") == SuccessCode && JsonValues.GetString(executed, "transactionStatus") == "Completed")
        {
            return Paid(executed);
        }

        // Not executed now: maybe it was executed before, maybe the buyer hasn't approved yet. Ask where it is.
        var status = await PostAsync("/tokenized/checkout/payment/status", new { paymentID = paymentId }, cancellationToken);
        var transactionStatus = JsonValues.GetString(status, "transactionStatus");

        if (transactionStatus == "Completed")
        {
            return Paid(status);
        }

        if (transactionStatus == "Initiated" || transactionStatus == "Inprogress" || transactionStatus == null)
        {
            return PaymentCheckResult.StillPending();
        }

        return PaymentCheckResult.Failed($"bKash: payment {transactionStatus}.");
    }

    private static PaymentCheckResult Paid(JsonElement answer)
    {
        var transactionId = JsonValues.GetString(answer, "trxID") ?? "-";
        var amount = JsonValues.GetDecimal(answer, "amount") ?? 0;
        return PaymentCheckResult.Paid(transactionId, amount);
    }

    private async Task<JsonElement> PostAsync(string path, object body, CancellationToken cancellationToken)
    {
        var token = await GetTokenAsync(cancellationToken);

        using var request = new HttpRequestMessage(HttpMethod.Post, _settings.BaseUrl.TrimEnd('/') + path);
        request.Headers.TryAddWithoutValidation("Authorization", token); // bKash wants the bare token, no "Bearer"
        request.Headers.Add("X-APP-Key", _settings.AppKey);
        request.Content = JsonContent.Create(body);

        return await SendAsync(request, path, cancellationToken);
    }

    private async Task<string> GetTokenAsync(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var token = _tokenStore.Get(now);
        if (token != null)
        {
            return token;
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, _settings.BaseUrl.TrimEnd('/') + "/tokenized/checkout/token/grant");
        request.Headers.Add("username", _settings.Username);
        request.Headers.Add("password", _settings.Password);
        request.Content = JsonContent.Create(new { app_key = _settings.AppKey, app_secret = _settings.AppSecret });

        var answer = await SendAsync(request, "token/grant", cancellationToken);
        var newToken = JsonValues.GetString(answer, "id_token");
        if (newToken == null)
        {
            var message = JsonValues.GetString(answer, "statusMessage") ?? JsonValues.GetString(answer, "msg") ?? "no id_token";
            throw new PaymentGatewayException($"bKash token: {message}.");
        }

        var lifetimeSeconds = (int)(JsonValues.GetDecimal(answer, "expires_in") ?? 3600);
        _tokenStore.Set(newToken, now.AddSeconds(lifetimeSeconds));
        return newToken;
    }

    private async Task<JsonElement> SendAsync(HttpRequestMessage request, string what, CancellationToken cancellationToken)
    {
        using var response = await _httpClient.SendAsync(request, cancellationToken);
        var text = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new PaymentGatewayException($"bKash {what}: HTTP {(int)response.StatusCode}.");
        }

        try
        {
            using var document = JsonDocument.Parse(text);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            throw new PaymentGatewayException($"bKash {what}: the answer is not JSON.");
        }
    }

    private static void CheckSuccess(JsonElement answer, string what)
    {
        var code = JsonValues.GetString(answer, "statusCode");
        if (code != SuccessCode)
        {
            var message = JsonValues.GetString(answer, "statusMessage") ?? "no message";
            throw new PaymentGatewayException($"bKash {what}: {code} {message}.");
        }
    }
}
