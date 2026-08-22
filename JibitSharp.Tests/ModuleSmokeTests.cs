using System.Net;
using System.Text;
using JibitSharp.Auth;
using JibitSharp.Generated.Models;
using JibitSharp.Tests.TestSupport;

namespace JibitSharp.Tests;

public class ModuleSmokeTests
{
    private static HttpResponseMessage JsonResponse(string json, HttpStatusCode statusCode = HttpStatusCode.OK)
        => new(statusCode) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task Cobank_InjectsBearerTokenAndReturnsTypedResponse()
    {
        var handler = new FakeHttpMessageHandler(request =>
        {
            if (request.RequestUri!.AbsolutePath == "/cobank/v1/tokens/generate")
            {
                return Task.FromResult(JsonResponse("""{"accessToken":"cobank-token","refreshToken":"cobank-refresh"}"""));
            }

            Assert.Equal("Bearer cobank-token", request.Headers.Authorization?.ToString());
            return Task.FromResult(JsonResponse("""{"trackId":"track-1"}"""));
        });

        var options = new JibitClientOptions { Cobank = new JibitCredentials("key", "secret") };
        using var client = new JibitClient(options, handler);

        var result = await client.Cobank.V1.Orders.Settlement.PostAsync(new SettlementRequestDTO());

        Assert.NotNull(result);
    }

    [Fact]
    public async Task Retry_After401_PreservesOriginalRequestBody()
    {
        var businessCallCount = 0;
        var businessRequestBodies = new List<byte[]>();
        var handler = new FakeHttpMessageHandler(async request =>
        {
            if (request.RequestUri!.AbsolutePath is "/cobank/v1/tokens/generate" or "/cobank/v1/tokens/refresh")
            {
                return JsonResponse("""{"accessToken":"cobank-token-1","refreshToken":"cobank-refresh"}""");
            }

            // Capture the body bytes now, since HttpClient disposes request content after sending.
            businessRequestBodies.Add(request.Content is null ? Array.Empty<byte>() : await request.Content.ReadAsByteArrayAsync());

            businessCallCount++;
            if (businessCallCount == 1)
            {
                return new HttpResponseMessage(HttpStatusCode.Unauthorized);
            }

            // Second call is the retry after a forced refresh.
            return JsonResponse("""{"trackId":"track-1"}""");
        });

        var options = new JibitClientOptions { Cobank = new JibitCredentials("key", "secret") };
        using var client = new JibitClient(options, handler);

        var request = new SettlementRequestDTO
        {
            Amount = 150000,
            PaymentId = "payment-1",
            SourceIban = "IR000000000000000000000001",
            DestinationIban = "IR000000000000000000000002",
        };

        var result = await client.Cobank.V1.Orders.Settlement.PostAsync(request);

        Assert.NotNull(result);
        Assert.Equal(2, businessCallCount);
        Assert.Equal(2, businessRequestBodies.Count);

        var firstBody = businessRequestBodies[0];
        var secondBody = businessRequestBodies[1];
        Assert.NotEmpty(firstBody);
        Assert.Equal(firstBody, secondBody);
    }

    [Fact]
    public async Task Ppg_InjectsBearerTokenAndReturnsTypedResponse()
    {
        var handler = new FakeHttpMessageHandler(request =>
        {
            if (request.RequestUri!.AbsolutePath == "/ppg/v3/tokens")
            {
                return Task.FromResult(JsonResponse("""{"accessToken":"ppg-token","refreshToken":"ppg-refresh"}"""));
            }

            Assert.Equal("Bearer ppg-token", request.Headers.Authorization?.ToString());
            return Task.FromResult(JsonResponse("""{"purchaseId":"p1"}"""));
        });

        var options = new JibitClientOptions { Ppg = new JibitCredentials("key", "secret") };
        using var client = new JibitClient(options, handler);

        var result = await client.Ppg.V3.Purchases.PostAsync(new CreatePurchaseRequest());

        Assert.NotNull(result);
    }

    [Fact]
    public async Task Ide_InjectsBearerTokenAndReturnsTypedResponse()
    {
        var handler = new FakeHttpMessageHandler(request =>
        {
            if (request.RequestUri!.AbsolutePath == "/ide/v1/tokens/generate")
            {
                return Task.FromResult(JsonResponse("""{"accessToken":"ide-token","refreshToken":"ide-refresh"}"""));
            }

            Assert.Equal("Bearer ide-token", request.Headers.Authorization?.ToString());
            return Task.FromResult(JsonResponse("""{"state":"CLEAN"}"""));
        });

        var options = new JibitClientOptions { Ide = new JibitCredentials("key", "secret") };
        using var client = new JibitClient(options, handler);

        var result = await client.Ide.V1.Services.Social.Credit.Inquiry.GetAsync();

        Assert.NotNull(result);
    }

    [Fact]
    public async Task Directdebit_InjectsBearerTokenAndReturnsTypedResponse()
    {
        var handler = new FakeHttpMessageHandler(request =>
        {
            if (request.RequestUri!.AbsolutePath == "/directdebit/api/v1/auth/authenticate")
            {
                return Task.FromResult(JsonResponse("""{"access_token":"dd-token","refresh_token":"dd-refresh"}"""));
            }

            Assert.Equal("Bearer dd-token", request.Headers.Authorization?.ToString());
            return Task.FromResult(JsonResponse("""{"transactionNo":"tx-1"}"""));
        });

        var options = new JibitClientOptions { Directdebit = new JibitCredentials("key", "secret") };
        using var client = new JibitClient(options, handler);

        var result = await client.Directdebit.Api.V1.Transaction.Collect.PostAsync(new TxCollectionDto());

        Assert.NotNull(result);
    }

    [Fact]
    public async Task Pulse_InjectsBearerTokenAndReturnsTypedResponse()
    {
        var handler = new FakeHttpMessageHandler(request =>
        {
            if (request.RequestUri!.AbsolutePath == "/pulse/api/v1/auth/authenticate")
            {
                return Task.FromResult(JsonResponse("""{"access_token":"pulse-token","refresh_token":"pulse-refresh"}"""));
            }

            Assert.Equal("Bearer pulse-token", request.Headers.Authorization?.ToString());
            return Task.FromResult(JsonResponse("""{"messageId":"m1"}"""));
        });

        var options = new JibitClientOptions { Pulse = new JibitCredentials("key", "secret") };
        using var client = new JibitClient(options, handler);

        var result = await client.Pulse.Api.V1.Message.Sms.Send.PostAsync(new SimpleSmsOrderRequest());

        Assert.NotNull(result);
    }

    [Fact]
    public async Task Mzahub_InjectsBearerTokenAndReturnsTypedResponse()
    {
        var handler = new FakeHttpMessageHandler(request =>
        {
            if (request.RequestUri!.AbsolutePath == "/mzahub/v1/auth/login")
            {
                return Task.FromResult(JsonResponse("""{"accessToken":"mzahub-token","refreshToken":"mzahub-refresh"}"""));
            }

            Assert.Equal("Bearer mzahub-token", request.Headers.Authorization?.ToString());
            return Task.FromResult(JsonResponse("""{"trackId":"track-1"}"""));
        });

        var options = new JibitClientOptions { Mzahub = new JibitCredentials("key", "secret") };
        using var client = new JibitClient(options, handler);

        var result = await client.Mzahub.V1.Contracts.Cancel.PostAsync(config =>
            config.QueryParameters.TrackId = "track-1");

        Assert.NotNull(result);
    }

    [Fact]
    public async Task NonSuccessResponse_ThrowsJibitApiExceptionWithCodeAndMessage()
    {
        var handler = new FakeHttpMessageHandler(request =>
        {
            if (request.RequestUri!.AbsolutePath == "/cobank/v1/tokens/generate")
            {
                return Task.FromResult(JsonResponse("""{"accessToken":"cobank-token","refreshToken":"cobank-refresh"}"""));
            }

            return Task.FromResult(JsonResponse("""{"code":"handler.not_found","message":"not found"}""", HttpStatusCode.NotFound));
        });

        var options = new JibitClientOptions { Cobank = new JibitCredentials("key", "secret") };
        using var client = new JibitClient(options, handler);

        var exception = await Assert.ThrowsAsync<JibitApiException>(
            () => client.Cobank.V1.Orders.Settlement.PostAsync(new SettlementRequestDTO()));

        Assert.Equal("handler.not_found", exception.Code);
        Assert.Equal("not found", exception.Message);
        Assert.Equal(404, exception.ResponseStatusCode);
    }

    [Fact]
    public async Task DifferentModule_ThrowsTheSameJibitApiExceptionType()
    {
        var handler = new FakeHttpMessageHandler(request =>
        {
            if (request.RequestUri!.AbsolutePath == "/ppg/v3/tokens")
            {
                return Task.FromResult(JsonResponse("""{"accessToken":"ppg-token","refreshToken":"ppg-refresh"}"""));
            }

            return Task.FromResult(JsonResponse("""{"code":"ppg.invalid","message":"invalid request"}""", HttpStatusCode.BadRequest));
        });

        var options = new JibitClientOptions { Ppg = new JibitCredentials("key", "secret") };
        using var client = new JibitClient(options, handler);

        var exception = await Assert.ThrowsAsync<JibitApiException>(
            () => client.Ppg.V3.Purchases.PostAsync(new CreatePurchaseRequest()));

        Assert.Equal("ppg.invalid", exception.Code);
    }

    [Fact]
    public async Task Alpha_NeverReceivesAnAuthorizationHeader()
    {
        var handler = new FakeHttpMessageHandler(request =>
        {
            Assert.False(request.Headers.Contains("Authorization"));
            return Task.FromResult(JsonResponse("\"ok\""));
        });

        using var client = new JibitClient(new JibitClientOptions(), handler);
        var body = new Microsoft.Kiota.Abstractions.MultipartBody();
        body.AddOrReplacePart("file", "application/octet-stream", new MemoryStream(new byte[] { 1, 2, 3 }), "card.jpg");

        await client.Alpha.Bank.Card.PostAsync(body);
    }
}
