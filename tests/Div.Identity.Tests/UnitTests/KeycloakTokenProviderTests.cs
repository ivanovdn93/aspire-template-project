using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using Div.Identity.Application.Services.Keycloak;
using Div.Identity.Application.Settings;
using Div.Identity.Domain.Keycloak;
using Div.Common.Infrastructure;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Div.Identity.Tests.UnitTests;

public sealed class KeycloakTokenProviderTests : IDisposable
{
    private readonly FakeHttpMessageHandler _handler = new();
    private readonly KeycloakTokenProvider _provider;
    private readonly FakeDateTimeProvider _dateTimeProvider = new();

    public KeycloakTokenProviderTests()
    {
        var httpClient = new HttpClient(_handler)
        {
            BaseAddress = new Uri("https://keycloak.test")
        };

        var httpClientFactory = Substitute.For<IHttpClientFactory>();
        httpClientFactory.CreateClient("KeycloakToken").Returns(httpClient);

        var options = Options.Create(new KeycloakSettings
        {
            OpenIdUrl = "https://keycloak.test/auth",
            AdminBaseUrl = "https://keycloak.test/admin",
            Realm = "test-realm",
            ClientId = "client-id",
            ClientSecret = "secret",
            AuthUrl = "https://keycloak.test/auth",
            TokenUrl = "https://keycloak.test/token",
            Authority = "authority",
            Audience = "audience",
            Resource = "resource"
        });

        var logger = Substitute.For<ILogger<KeycloakTokenProvider>>();
        _provider = new KeycloakTokenProvider(httpClientFactory, options, logger, _dateTimeProvider);
    }

    [Fact]
    public async Task GetAccessTokenAsync_ShouldReturnCachedToken_WhenNotExpired()
    {
        _handler.Enqueue(CreateResponse("token-1", expiresIn: 120));

        var first = await _provider.GetAccessTokenAsync();
        var second = await _provider.GetAccessTokenAsync();

        first.Should().Be("token-1");
        second.Should().Be("token-1");
        _handler.CallCount.Should().Be(1);
    }

    [Fact]
    public async Task GetAccessTokenAsync_ShouldRefreshToken_WhenExpired()
    {
        _handler.Enqueue(CreateResponse("expired-token", expiresIn: 1));
        _handler.Enqueue(CreateResponse("fresh-token", expiresIn: 60));

        var first = await _provider.GetAccessTokenAsync();
        _dateTimeProvider.AdvanceSeconds(120);
        var second = await _provider.GetAccessTokenAsync();

        first.Should().Be("expired-token");
        second.Should().Be("fresh-token");
        _handler.CallCount.Should().Be(2);
    }

    [Fact]
    public async Task GetAccessTokenAsync_WhenRequestFails_ShouldThrow()
    {
        _handler.Enqueue(new HttpResponseMessage(HttpStatusCode.InternalServerError));

        var action = async () => await _provider.GetAccessTokenAsync();

        await action.Should().ThrowAsync<HttpRequestException>();
        _handler.CallCount.Should().Be(1);
    }

    private static HttpResponseMessage CreateResponse(string token, int expiresIn)
    {
        var payload = JsonSerializer.Serialize(new TokenResponse
        {
            AccessToken = token,
            ExpiresIn = expiresIn
        });

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json")
        };
    }

    public void Dispose()
    {
        _handler.Dispose();
        GC.SuppressFinalize(this);
    }

    private sealed class FakeHttpMessageHandler : HttpMessageHandler
    {
        public Queue<HttpResponseMessage> Responses { get; } = new();

        public int CallCount { get; private set; }

        public void Enqueue(HttpResponseMessage response) => Responses.Enqueue(response);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;

            if (Responses.Count == 0)
            {
                throw new InvalidOperationException("No response configured for request.");
            }

            return Task.FromResult(Responses.Dequeue());
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                while (Responses.TryDequeue(out var response))
                {
                    response.Dispose();
                }
            }

            base.Dispose(disposing);
        }
    }

    private sealed class FakeDateTimeProvider : IDateTimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UtcNow;

        public DateTime UtcNow => _now.UtcDateTime;
        public DateTime UtcToday => _now.UtcDateTime.Date;
        public DateTimeOffset UtcNowOffset => _now;
        public long UnixTimeSeconds => _now.ToUnixTimeSeconds();
        public long UnixTimeMilliseconds => _now.ToUnixTimeMilliseconds();
        public DateTimeOffset FromUnixTimeSeconds(long unixTimeSeconds) => DateTimeOffset.FromUnixTimeSeconds(unixTimeSeconds);
        public DateTimeOffset FromUnixTimeMilliseconds(long unixTimeMilliseconds) => DateTimeOffset.FromUnixTimeMilliseconds(unixTimeMilliseconds);
        public long ToUnixTimeSeconds(DateTimeOffset dateTimeOffset) => dateTimeOffset.ToUnixTimeSeconds();
        public long ToUnixTimeMilliseconds(DateTimeOffset dateTimeOffset) => dateTimeOffset.ToUnixTimeMilliseconds();

        public void AdvanceSeconds(int seconds) => _now = _now.AddSeconds(seconds);
    }
}
