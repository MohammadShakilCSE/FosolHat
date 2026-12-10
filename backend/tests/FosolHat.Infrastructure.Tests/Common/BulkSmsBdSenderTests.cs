using System.Net;
using FosolHat.Application.Common;
using FosolHat.Application.Notifications.Interfaces;
using FosolHat.Infrastructure.Common.Sms;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace FosolHat.Infrastructure.Tests.Common;

public class BulkSmsBdSenderTests
{
    [Fact]
    public async Task Posts_the_message_with_the_number_without_plus()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, """{"response_code":202,"message_id":1,"success_message":"SMS Submitted Successfully"}""");
        var sender = CreateSender(handler);

        await sender.SendAsync("+8801712345678", "আপনার অর্ডার পথে আছে", TestContext.Current.CancellationToken);

        Assert.Equal(HttpMethod.Post, handler.Request!.Method);
        Assert.Equal("https://bulksmsbd.net/api/smsapi", handler.Request.RequestUri!.ToString());
        Assert.Contains("number=8801712345678", handler.Body);
        Assert.Contains("api_key=test-key", handler.Body);
        Assert.Contains("senderid=8809601000000", handler.Body);
        Assert.Contains(Uri.EscapeDataString("আপনার অর্ডার পথে আছে").Replace("%20", "+"), handler.Body);
    }

    [Fact]
    public async Task Accepts_a_plain_202_answer()
    {
        var sender = CreateSender(new FakeHandler(HttpStatusCode.OK, "202"));

        await sender.SendAsync("+8801712345678", "Hello", TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Throws_with_the_meaning_of_a_known_error_code()
    {
        var sender = CreateSender(new FakeHandler(HttpStatusCode.OK, """{"response_code":1007,"error_message":"Balance Insufficient"}"""));

        var exception = await Assert.ThrowsAsync<SmsGatewayException>(
            () => sender.SendAsync("+8801712345678", "Hello", TestContext.Current.CancellationToken));

        Assert.Contains("1007", exception.Message);
        Assert.Contains("balance insufficient", exception.Message);
        Assert.DoesNotContain("01712345678", exception.Message);
    }

    [Fact]
    public async Task Throws_on_an_http_error()
    {
        var sender = CreateSender(new FakeHandler(HttpStatusCode.BadGateway, "Bad gateway"));

        var exception = await Assert.ThrowsAsync<SmsGatewayException>(
            () => sender.SendAsync("+8801712345678", "Hello", TestContext.Current.CancellationToken));

        Assert.Contains("502", exception.Message);
    }

    [Fact]
    public async Task Throws_when_the_answer_has_no_code()
    {
        var sender = CreateSender(new FakeHandler(HttpStatusCode.OK, "<html>maintenance</html>"));

        await Assert.ThrowsAsync<SmsGatewayException>(
            () => sender.SendAsync("+8801712345678", "Hello", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Otp_sender_sends_the_code_as_a_bangla_sms()
    {
        var smsSender = Substitute.For<ISmsSender>();
        var otpSender = new SmsOtpSender(smsSender, NullLogger<SmsOtpSender>.Instance);

        await otpSender.SendAsync("+8801712345678", "123456", TestContext.Current.CancellationToken);

        await smsSender.Received(1).SendAsync("+8801712345678", Arg.Is<string>(text => text.Contains("123456")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Otp_sender_turns_a_gateway_failure_into_sms_failed()
    {
        var smsSender = Substitute.For<ISmsSender>();
        smsSender.SendAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).ThrowsAsync(new SmsGatewayException("BulkSMSBD refused the SMS: 1007."));
        var otpSender = new SmsOtpSender(smsSender, NullLogger<SmsOtpSender>.Instance);

        var exception = await Assert.ThrowsAsync<ServiceUnavailableException>(
            () => otpSender.SendAsync("+8801712345678", "123456", TestContext.Current.CancellationToken));

        Assert.Equal("otp.sms_failed", exception.Code);
    }

    private static BulkSmsBdSender CreateSender(FakeHandler handler)
    {
        var settings = new SmsSettings
        {
            Provider = SmsProviders.BulkSmsBd,
            BulkSmsBd = new BulkSmsBdSettings { ApiKey = "test-key", SenderId = "8809601000000" },
        };
        return new BulkSmsBdSender(new HttpClient(handler), Options.Create(settings), NullLogger<BulkSmsBdSender>.Instance);
    }

    /// <summary>Answers every request with a fixed status and body, and remembers the request.</summary>
    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _status;
        private readonly string _answer;

        public FakeHandler(HttpStatusCode status, string answer)
        {
            _status = status;
            _answer = answer;
        }

        public HttpRequestMessage? Request { get; private set; }
        public string Body { get; private set; } = string.Empty;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            Body = request.Content == null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(_status) { Content = new StringContent(_answer) };
        }
    }
}
