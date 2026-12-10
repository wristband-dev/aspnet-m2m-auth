using System.Diagnostics;
using System.Net;

using Microsoft.Extensions.Options;

using Moq;

namespace Wristband.AspNet.Auth.M2M.Tests;

public class WristbandM2MAuthServiceTests
{
    private IOptions<WristbandM2MAuthOptions> CreateValidOptions()
    {
        return Options.Create(new WristbandM2MAuthOptions
        {
            WristbandApplicationVanityDomain = "test.wristband.com",
            ClientId = "test-client-id",
            ClientSecret = "test-client-secret",
            TokenExpirationBuffer = TimeSpan.FromSeconds(60),
            BackgroundTokenRefreshInterval = TimeSpan.FromMinutes(1)
        });
    }

    [Fact]
    public void Constructor_ThrowsArgumentNullException_WhenOptionsIsNull()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new WristbandM2MAuthService(Options.Create<WristbandM2MAuthOptions>(null!))
        );
    }

    [Fact]
    public void Constructor_ThrowsArgumentException_WhenBackgroundTokenRefreshIntervalIsTooShort()
    {
        var options = new WristbandM2MAuthOptions
        {
            WristbandApplicationVanityDomain = "test.wristband.com",
            ClientId = "test-client-id",
            ClientSecret = "test-client-secret",
            TokenExpirationBuffer = TimeSpan.FromSeconds(60),
            BackgroundTokenRefreshInterval = TimeSpan.FromSeconds(30),
        };

        Assert.Throws<ArgumentException>(() => new WristbandM2MAuthService(Options.Create(options)));
    }

    [Fact]
    public void Constructor_ThrowsArgumentException_WhenTokenExpirationBufferIsNegative()
    {
        var options = new WristbandM2MAuthOptions
        {
            WristbandApplicationVanityDomain = "test.wristband.com",
            ClientId = "test-client-id",
            ClientSecret = "test-client-secret",
            TokenExpirationBuffer = TimeSpan.FromSeconds(-1),
            BackgroundTokenRefreshInterval = TimeSpan.FromMinutes(1)
        };

        Assert.Throws<ArgumentException>(() => new WristbandM2MAuthService(Options.Create(options)));
    }

    [Fact]
    public async Task GetTokenAsync_CallsTokenClient_GetM2MToken_AndCachesToken()
    {
        // Mock the client
        var mockClient = new Mock<IWristbandApiClient>();
        mockClient
            .Setup(c => c.GetM2MToken())
            .ReturnsAsync(new TokenResponse
            {
                AccessToken = "new-access-token",
                ExpiresIn = 3600,
                TokenType = "bearer",
            });
        var service = new WristbandM2MAuthService(CreateValidOptions());

        // Use reflection to inject the mock client
        var clientField = typeof(WristbandM2MAuthService)
            .GetField("_wristbandApiClient", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        clientField?.SetValue(service, mockClient.Object);
        var semaphoreField = typeof(WristbandM2MAuthService)
            .GetField("_semaphore", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var semaphore = semaphoreField?.GetValue(service) as SemaphoreSlim;

        var token = await service.GetTokenAsync();

        Assert.Equal("new-access-token", token);
        mockClient.Verify(c => c.GetM2MToken(), Times.Once);
        // The semaphore should be fully released (CurrentCount == 1)
        Assert.Equal(1, semaphore?.CurrentCount);
    }

    [Fact]
    public async Task GetTokenAsync_ReturnsCachedToken_WhenTokenIsAlreadyValid()
    {
        var options = CreateValidOptions();
        var mockClient = new Mock<IWristbandApiClient>();
        var service = new WristbandM2MAuthService(options);

        // Use reflection to set a valid cached token
        var tokenField = typeof(WristbandM2MAuthService)
            .GetField("_cachedToken", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var expiryField = typeof(WristbandM2MAuthService)
            .GetField("_tokenExpiry", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var semaphoreField = typeof(WristbandM2MAuthService)
            .GetField("_semaphore", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var semaphore = semaphoreField?.GetValue(service) as SemaphoreSlim;

        tokenField?.SetValue(service, "cached-token");
        expiryField?.SetValue(service, DateTime.UtcNow.AddHours(1));

        // Use reflection to inject the mock client
        var clientField = typeof(WristbandM2MAuthService)
            .GetField("_wristbandApiClient", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        clientField?.SetValue(service, mockClient.Object);

        var token = await service.GetTokenAsync();

        Assert.Equal("cached-token", token);
        mockClient.Verify(c => c.GetM2MToken(), Times.Never);
        Assert.Equal(1, semaphore?.CurrentCount);
    }

    [Fact]
    public void ClearToken_ResetsTokenAndExpiry()
    {
        var service = new WristbandM2MAuthService(CreateValidOptions());

        // Use reflection to set a valid cached token
        var tokenField = typeof(WristbandM2MAuthService)
            .GetField("_cachedToken", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var expiryField = typeof(WristbandM2MAuthService)
            .GetField("_tokenExpiry", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        tokenField?.SetValue(service, "test-token");
        expiryField?.SetValue(service, DateTime.UtcNow.AddHours(1));

        service.ClearToken();

        // Assert via reflection
        var clearedToken = tokenField?.GetValue(service) as string;
        var clearedExpiry = (DateTime)expiryField?.GetValue(service)!;
        Assert.Equal(string.Empty, clearedToken);
        Assert.Equal(DateTime.MinValue, clearedExpiry);
    }

    [Fact]
    public async Task GetTokenAsync_RetriesOnServerError()
    {
        // Setup to throw server errors on first two attempts, then succeed
        var mockClient = new Mock<IWristbandApiClient>();
        mockClient
            .SetupSequence(c => c.GetM2MToken())
            .ThrowsAsync(new HttpRequestException("Server Error 1", null, HttpStatusCode.InternalServerError))
            .ThrowsAsync(new HttpRequestException("Server Error 2", null, HttpStatusCode.ServiceUnavailable))
            .ReturnsAsync(new TokenResponse
            {
                AccessToken = "retry-success-token",
                ExpiresIn = 3600,
                TokenType = "bearer"
            });
        var service = new WristbandM2MAuthService(CreateValidOptions());

        // Use reflection to inject the mock client
        var clientField = typeof(WristbandM2MAuthService)
            .GetField("_wristbandApiClient", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        clientField?.SetValue(service, mockClient.Object);
        var semaphoreField = typeof(WristbandM2MAuthService)
            .GetField("_semaphore", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var semaphore = semaphoreField?.GetValue(service) as SemaphoreSlim;

        var token = await service.GetTokenAsync();

        Assert.Equal("retry-success-token", token);
        mockClient.Verify(c => c.GetM2MToken(), Times.Exactly(3));
        Assert.Equal(1, semaphore?.CurrentCount);
    }

    [Fact]
    public async Task GetTokenAsync_ThrowsOnClientError()
    {
        var mockClient = new Mock<IWristbandApiClient>();
        mockClient
            .Setup(c => c.GetM2MToken())
            .ThrowsAsync(new HttpRequestException("Bad Request", null, HttpStatusCode.BadRequest));
        var service = new WristbandM2MAuthService(CreateValidOptions());

        // Use reflection to inject the mock client
        var clientField = typeof(WristbandM2MAuthService)
            .GetField("_wristbandApiClient", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        clientField?.SetValue(service, mockClient.Object);
        var semaphoreField = typeof(WristbandM2MAuthService)
            .GetField("_semaphore", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var semaphore = semaphoreField?.GetValue(service) as SemaphoreSlim;

        await Assert.ThrowsAsync<HttpRequestException>(() => service.GetTokenAsync());
        mockClient.Verify(c => c.GetM2MToken(), Times.Once);
        Assert.Equal(1, semaphore?.CurrentCount);
    }

    [Fact]
    public async Task GetTokenAsync_DoublesDelayBetweenRetries()
    {
        var mockClient = new Mock<IWristbandApiClient>();
        mockClient
            .SetupSequence(c => c.GetM2MToken())
            .ThrowsAsync(new HttpRequestException("Server Error 1", null, HttpStatusCode.InternalServerError))
            .ThrowsAsync(new HttpRequestException("Server Error 2", null, HttpStatusCode.InternalServerError))
            .ReturnsAsync(new TokenResponse
            {
                AccessToken = "retry-success-token",
                ExpiresIn = 3600,
                TokenType = "bearer"
            });
        var service = CreateServiceWithMockClient(mockClient, CreateValidOptions());

        var stopwatch = Stopwatch.StartNew();
        await service.GetTokenAsync();
        stopwatch.Stop();

        // 100ms before the second attempt and 200ms before the third, with some allowance for timer precision.
        Assert.True(
            stopwatch.ElapsedMilliseconds >= 280,
            $"Expected about 300ms of retry delays, but the call took {stopwatch.ElapsedMilliseconds}ms");
        mockClient.Verify(c => c.GetM2MToken(), Times.Exactly(3));
    }

    [Fact]
    public async Task GetTokenAsync_RetriesOnNetworkErrors()
    {
        // A connection failure has no status code. HttpClient throws TaskCanceledException on a timeout.
        var mockClient = new Mock<IWristbandApiClient>();
        mockClient
            .SetupSequence(c => c.GetM2MToken())
            .ThrowsAsync(new HttpRequestException("Connection refused"))
            .ThrowsAsync(new TaskCanceledException("Request timed out"))
            .ReturnsAsync(new TokenResponse
            {
                AccessToken = "retry-success-token",
                ExpiresIn = 3600,
                TokenType = "bearer"
            });
        var service = CreateServiceWithMockClient(mockClient, CreateValidOptions());

        var token = await service.GetTokenAsync();

        Assert.Equal("retry-success-token", token);
        mockClient.Verify(c => c.GetM2MToken(), Times.Exactly(3));
    }

    [Fact]
    public async Task GetTokenAsync_ThrowsLastError_AfterThreeServerErrors()
    {
        var mockClient = new Mock<IWristbandApiClient>();
        mockClient
            .SetupSequence(c => c.GetM2MToken())
            .ThrowsAsync(new HttpRequestException("Server Error 1", null, HttpStatusCode.InternalServerError))
            .ThrowsAsync(new HttpRequestException("Server Error 2", null, HttpStatusCode.BadGateway))
            .ThrowsAsync(new HttpRequestException("Server Error 3", null, HttpStatusCode.ServiceUnavailable));
        var service = CreateServiceWithMockClient(mockClient, CreateValidOptions());

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => service.GetTokenAsync());

        Assert.Equal("Server Error 3", ex.Message);
        mockClient.Verify(c => c.GetM2MToken(), Times.Exactly(3));
    }

    [Fact]
    public async Task GetTokenAsync_ThrowsAfterThreeNetworkErrors()
    {
        var mockClient = new Mock<IWristbandApiClient>();
        mockClient
            .Setup(c => c.GetM2MToken())
            .ThrowsAsync(new HttpRequestException("Connection refused"));
        var service = CreateServiceWithMockClient(mockClient, CreateValidOptions());

        await Assert.ThrowsAsync<HttpRequestException>(() => service.GetTokenAsync());
        mockClient.Verify(c => c.GetM2MToken(), Times.Exactly(3));
    }

    [Fact]
    public async Task GetTokenAsync_DoesNotRetryNonHttpErrors()
    {
        var mockClient = new Mock<IWristbandApiClient>();
        mockClient
            .Setup(c => c.GetM2MToken())
            .ThrowsAsync(new InvalidOperationException("Unexpected error"));
        var service = CreateServiceWithMockClient(mockClient, CreateValidOptions());

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetTokenAsync());
        mockClient.Verify(c => c.GetM2MToken(), Times.Once);
    }

    [Fact]
    public async Task BackgroundTokenRefreshLoop_KeepsRunning_AfterFailedRefresh()
    {
        var mockClient = new Mock<IWristbandApiClient>();
        mockClient
            .SetupSequence(c => c.GetM2MToken())
            .ThrowsAsync(new InvalidOperationException("Refresh failed"))
            .ReturnsAsync(new TokenResponse
            {
                AccessToken = "background-token",
                ExpiresIn = 3600,
                TokenType = "bearer"
            });
        var service = CreateServiceWithMockClient(mockClient, CreateOptionsWithoutBackgroundRefresh());

        var loopTask = StartBackgroundRefreshLoop(service, TimeSpan.FromMilliseconds(50));
        await WaitForTokenRequestsAsync(mockClient, 2);
        await StopBackgroundRefreshLoopAsync(service, loopTask);

        Assert.True(loopTask.IsCompletedSuccessfully);
        Assert.Equal("background-token", await service.GetTokenAsync());
        mockClient.Verify(c => c.GetM2MToken(), Times.Exactly(2));
    }

    [Fact]
    public async Task BackgroundTokenRefreshLoop_KeepsRunning_AfterTimedOutRefresh()
    {
        // A timeout throws TaskCanceledException, which must not be mistaken for a shutdown.
        var mockClient = new Mock<IWristbandApiClient>();
        mockClient
            .SetupSequence(c => c.GetM2MToken())
            .ThrowsAsync(new TaskCanceledException("Request timed out"))
            .ThrowsAsync(new TaskCanceledException("Request timed out"))
            .ThrowsAsync(new TaskCanceledException("Request timed out"))
            .ReturnsAsync(new TokenResponse
            {
                AccessToken = "background-token",
                ExpiresIn = 3600,
                TokenType = "bearer"
            });
        var service = CreateServiceWithMockClient(mockClient, CreateOptionsWithoutBackgroundRefresh());

        var loopTask = StartBackgroundRefreshLoop(service, TimeSpan.FromMilliseconds(50));
        await WaitForTokenRequestsAsync(mockClient, 4);
        await StopBackgroundRefreshLoopAsync(service, loopTask);

        Assert.True(loopTask.IsCompletedSuccessfully);
        Assert.Equal("background-token", await service.GetTokenAsync());
        mockClient.Verify(c => c.GetM2MToken(), Times.Exactly(4));
    }

    [Fact]
    public void Dispose_CancelsCancellationTokenSource()
    {
        var service = new WristbandM2MAuthService(CreateValidOptions());

        // Use reflection to get the cancellation token source
        var ctsField = typeof(WristbandM2MAuthService)
            .GetField("_cts", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var cts = ctsField?.GetValue(service) as CancellationTokenSource;

        service.Dispose();

        Assert.True(cts?.IsCancellationRequested);
    }

    private static WristbandM2MAuthOptions CreateOptionsWithoutBackgroundRefresh()
    {
        return new WristbandM2MAuthOptions
        {
            WristbandApplicationVanityDomain = "test.wristband.com",
            ClientId = "test-client-id",
            ClientSecret = "test-client-secret",
        };
    }

    private static WristbandM2MAuthService CreateServiceWithMockClient(
        Mock<IWristbandApiClient> mockClient,
        WristbandM2MAuthOptions options)
    {
        return CreateServiceWithMockClient(mockClient, Options.Create(options));
    }

    private static WristbandM2MAuthService CreateServiceWithMockClient(
        Mock<IWristbandApiClient> mockClient,
        IOptions<WristbandM2MAuthOptions> options)
    {
        var service = new WristbandM2MAuthService(options);
        var clientField = typeof(WristbandM2MAuthService)
            .GetField("_wristbandApiClient", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        clientField?.SetValue(service, mockClient.Object);
        return service;
    }

    // Runs the private background refresh loop directly, so a short interval can be used.
    // The constructor only allows intervals of at least 1 minute.
    private static Task StartBackgroundRefreshLoop(WristbandM2MAuthService service, TimeSpan interval)
    {
        var loopMethod = typeof(WristbandM2MAuthService)
            .GetMethod("BackgroundTokenRefreshLoop", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        return (Task)loopMethod!.Invoke(service, new object[] { interval })!;
    }

    private static async Task StopBackgroundRefreshLoopAsync(WristbandM2MAuthService service, Task loopTask)
    {
        var ctsField = typeof(WristbandM2MAuthService)
            .GetField("_cts", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var cts = (CancellationTokenSource)ctsField!.GetValue(service)!;
        cts.Cancel();
        await loopTask;
    }

    private static async Task WaitForTokenRequestsAsync(Mock<IWristbandApiClient> mockClient, int expectedCount)
    {
        var timeout = Stopwatch.StartNew();
        while (mockClient.Invocations.Count < expectedCount && timeout.Elapsed < TimeSpan.FromSeconds(5))
        {
            await Task.Delay(10);
        }
    }
}
