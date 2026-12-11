<div align="center">
  <a href="https://wristband.dev">
    <picture>
      <img src="https://assets.wristband.dev/images/email_branding_logo_v1.png" alt="Wristband" width="297" height="64">
    </picture>
  </a>
  <p align="center">
    Enterprise-ready auth that is secure by default, truly multi-tenant, and ungated for small businesses.
  </p>
  <p align="center">
    <b>
      <a href="https://wristband.dev">Website</a> • 
      <a href="https://docs.wristband.dev/">Documentation</a> • 
      <a href="https://docs.wristband.dev/llms.txt">LLMs.txt</a>
    </b>
  </p>
</div>

<br/>

---

<br/>

# Wristband Machine-to-Machine (M2M) Authentication SDK for ASP.NET Core

[![NuGet](https://img.shields.io/nuget/v/Wristband.AspNet.Auth.M2M?label=NuGet)](https://www.nuget.org/packages/Wristband.AspNet.Auth.M2M/)
[![version number](https://img.shields.io/github/v/release/wristband-dev/aspnet-m2m-auth?color=green&label=version)](https://github.com/wristband-dev/aspnet-m2m-auth/releases)
[![Actions Status](https://github.com/wristband-dev/aspnet-m2m-auth/workflows/Test/badge.svg)](https://github.com/wristband-dev/aspnet-m2m-auth/actions)
[![License](https://img.shields.io/github/license/wristband-dev/aspnet-m2m-auth)](https://github.com/wristband-dev/aspnet-m2m-auth/blob/main/LICENSE)

This ASP.NET Core SDK enables Wristband machine-to-machine (M2M) OAuth2 clients to securely retrieve, cache, and refresh access tokens. Designed for server-to-server communication, it automates M2M token management with zero user interaction.

You can learn more about how authentication works in Wristband in our documentation:

- [Machine-to-machine Integration Pattern](https://docs.wristband.dev/docs/machine-to-machine-integration)

<br/>

---

## Table of Contents

- [Requirements](#requirements)
- [Usage](#usage)
  - [1) Installation](#1-installation)
  - [2) Wristband Configuration](#2-wristband-configuration)
  - [3) SDK Configuration](#3-sdk-configuration)
  - [4) Register SDK and Get Token on Server Startup](#4-register-sdk-and-get-token-on-server-startup)
  - [5) Inject M2M Auth into Your HTTP Client](#5-inject-m2m-auth-into-your-http-client)
- [Token Caching and Refresh](#token-caching-and-refresh)
- [SDK Configuration Options](#sdk-configuration-options)
- [API](#api)
- [Related Wristband SDKs](#related-wristband-sdks)
- [Wristband ASP.NET M2M Demo App](#wristband-aspnet-m2m-demo-app)
- [Questions](#questions)

<br/>

## Requirements

This SDK is supported for versions .NET 8 and above.

<br/>

## Usage

### 1) Installation

This SDK is available in [Nuget](https://www.nuget.org/organization/wristband) and can be installed with the `dotnet` CLI:
```sh
dotnet add package Wristband.AspNet.Auth.M2M
```

Or it can also be installed through the Package Manager Console as well:
```sh
Install-Package Wristband.AspNet.Auth.M2M
```

You should see the dependency added to your `.csproj` file:

```xml
<ItemGroup>
  <PackageReference Include="Wristband.AspNet.Auth.M2M" Version="0.2.0" />
</ItemGroup>
```

### 2) Wristband Configuration

First, you'll need to make sure you have an Application in your Wristband Dashboard account. If you haven't done so yet, refer to our docs on [Creating an Application](https://docs.wristband.dev/docs/setting-up-your-wristband-account).
- For new Wristband Applications, you can give any dummy value for the Login Url, such as `https://example.com`, since M2M auth doesn't rely on Login URLs.
- **Make sure to copy the Application Vanity Domain for next steps, which can be found in "Application Settings" for your Wristband Application.**

Then, you'll create a Machine-to-machine OAuth2 Client under that Application while still in the Dashboard.
- **Make sure to have your OAuth2 Client's Client Id and Client Secret handy for next steps, which you'll have the opportunity to copy during creation.**

The Application Vanity Domain, Client ID, and Client Secret values are needed to configure your ASP.NET server.

### 3) SDK Configuration

There are both secret and non-secret values we'll need to set up for the SDK.

#### Non-Secret Values Configuration

To enable proper communication between your ASP.NET server and Wristband, add the following configuration section to your `appsettings.json` file, replacing all placeholder values with your own.

```json
"WristbandM2MAuthConfig": {
  "ClientId": "--some-identifier--",
  "WristbandApplicationVanityDomain": "sometest-account.us.wristband.dev"
},
```

#### Secret Values Configuration

To configure the Client Secret that the SDK relies on in a secure manner during local testing, you can use .NET User Secrets:

1. Initialize user secrets in your project:
```sh
dotnet user-secrets init
```

This will add a "UserSecretsId" to your `.csproj` file that looks like this:
```xml
<PropertyGroup>
  <UserSecretsId>a-randomly-generated-guid</UserSecretsId>
</PropertyGroup>
```

2. Set your secrets using the CLI:
```sh
dotnet user-secrets set "WristbandM2MAuthConfig:ClientSecret" "your-client-secret"
```

Alternatively, you can manage secrets through Visual Studio by right-clicking your project and selecting "Manage User Secrets". Then add the following to `secrets.json`:

```json
{
  "WristbandM2MAuthConfig": {
    "ClientSecret": "your-client-secret",
  }
}
```

3. During development, the secrets will automatically be loaded when you create your WebApplication builder for the following methods:
- A `secrets.json` in development, or,
- Environment variables prefixed with `ASPNETCORE_`

```csharp
var builder = WebApplication.CreateBuilder(args);
```

You can also explicitly load secrets through the User Secrets configuration provider:

```csharp
builder.Configuration.AddUserSecrets<Program>();
```

Or you can explicitly load from a JSON file:
```csharp
builder.Configuration.AddJsonFile("mysecrets.json", optional: true);
```

In production, another alternative to environment variables is a secure configuration management system:

```csharp
builder.Configuration.AddAzureKeyVault(
    new Uri("https://your-vault.vault.azure.net/"),
    new DefaultAzureCredential());
```

> [!NOTE]
> User secrets are for development only. For production, use environment variables or your platform's secure configuration management system.

### 4) Register SDK and Get Token on Server Startup

In your `Program.cs` file, you'll need to do two things: register the SDK and fetch an access token during server startup.

#### SDK Registration

There are two configuration approaches to registering the M2M auth SDK:

##### Default Singleton Service

A default singleton service in C# is ideal when you only need one shared instance of a service throughout your server, with no variations in behavior or configuration.

```csharp
// Program.cs
using Wristband.AspNet.Auth.M2M;

var builder = WebApplication.CreateBuilder(args);

// Register Wristband M2M authentication service.
builder.Services.AddWristbandM2MAuth(options =>
{
    var m2mAuthConfig = builder.Configuration.GetSection("WristbandM2MAuthConfig");
    options.WristbandApplicationVanityDomain = m2mAuthConfig["WristbandApplicationVanityDomain"];
    options.ClientId = m2mAuthConfig["ClientId"];
    options.ClientSecret = m2mAuthConfig["ClientSecret"];
});

...
```

##### Named Services

Named services (or multiple registered instances using different OAuth2 Clients) allow you to configure and use multiple M2M clients in the same server.

You can accomodate this pattern in your `appsettings.json` by structuring similar to the following:

```json
{
  "WristbandM2MAuthConfig": {
    "auth01": {
      "ClientId": "--some-identifier--",
      "WristbandApplicationVanityDomain": "sometest-account.us.wristband.dev"
    },
    "auth02": {
      "ClientId": "--another-identifier--",
      "WristbandApplicationVanityDomain": "sometest-account.us.wristband.dev"
    }
  },
}
```

Then in `Program.cs`, you can register the different M2M OAuth2 clients as follows:

```csharp
// Program.cs
using Wristband.AspNet.Auth.M2M;

builder.Services.AddWristbandM2MAuth("auth01", options =>
{
    var m2mAuth01Config = builder.Configuration.GetSection("WristbandM2MAuthConfig:auth01");
    options.WristbandApplicationVanityDomain = m2mAuth01Config["WristbandApplicationVanityDomain"];
    options.ClientId = m2mAuth01Config["ClientId"];
    options.ClientSecret = m2mAuth01Config["ClientSecret"];
});
builder.Services.AddWristbandM2MAuth("auth02", options =>
{
    var m2mAuth02Config = builder.Configuration.GetSection("WristbandM2MAuthConfig:auth02");
    options.WristbandApplicationVanityDomain = m2mAuth02Config["WristbandApplicationVanityDomain"];
    options.ClientId = m2mAuth02Config["ClientId"];
    options.ClientSecret = m2mAuth02Config["ClientSecret"];
});

...
```

#### Initialize Access Token Cache

Initialize the Wristband client to get the initial token during startup.

**Default Singleton Service**
```csharp
// Program.cs

...

try
{
    // Load the access token into the cache
    var wristbandM2MAuth = app.Services.GetRequiredService<IWristbandM2MAuthService>();
    await wristbandM2MAuth.GetTokenAsync();
}
catch (Exception ex)
{
    Console.WriteLine("Failed to retrieve initial M2M token: " + ex);
}

app.Run();
```

**Named Services**
```csharp
// Program.cs

...

try
{
    // Load the access token into the cache
    var serviceFactory = app.Services.GetRequiredService<WristbandM2MAuthServiceFactory>();
    var wristbandM2MAuth = serviceFactory.GetService("auth01");
    await wristbandM2MAuth.GetTokenAsync();
}
catch (Exception ex)
{
    Console.WriteLine("[M2M AUTH] Failed to retrieve initial M2M token: " + ex);
}

app.Run();
```

### 5) Inject M2M Auth into Your HTTP Client

You can use dependency injection to provide an instance of `WristbandM2MAuthService` to any HTTP client, allowing you to retrieve access tokens for authenticated downstream requests. If a token becomes invalid and usage results in unauthorized errors, you should clear the cached token to prevent repeated failures.

**Default Singleton Service**
```csharp
// ProtectedApiClient.cs
using System.Net;
using System.Net.Http.Headers;
using Wristband.AspNet.Auth.M2M;

public class ProtectedApiClient
{
    private readonly HttpClient _client;
    private readonly IWristbandM2MAuthService _wristbandM2MAuth;

    public ProtectedApiClient(HttpClient client, IWristbandM2MAuthService wristbandM2MAuth)
    {
        _client = client;
        _client.BaseAddress = new Uri("http://localhost:8080");
        _client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        // Wristband M2M Auth
        _wristbandM2MAuth = wristbandM2MAuth;
    }

    public async Task<ResponseDto> GetProtectedDataAsync()
    {
        // Get the token from the M2M client (may refresh token if expired)
        var token = await _wristbandM2MAuth.GetTokenAsync();

        // Attach Bearer token to request
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/protected/data");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        
        // Call the Protected API
        var response = await _client.SendAsync(request);

        // Clear the token cache for any unauthorized errors
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            _wristbandM2MAuth.ClearToken();
        }

        // Ensure success and return response data
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ResponseDto>();
    }
}
```

**Named Services**
```csharp
// ProtectedApiClient.cs
using System.Net;
using System.Net.Http.Headers;
using Wristband.AspNet.Auth.M2M;

public class ProtectedApiClient
{
    private readonly HttpClient _client;
    private readonly IWristbandM2MAuthService _wristbandM2MAuth;

    public ProtectedApiClientWithFactory(HttpClient client, WristbandM2MAuthServiceFactory authServiceFactory)
    {
        _client = client;
        _client.BaseAddress = new Uri("http://localhost:8080");
        _client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        // Wristband M2M Auth - retrieve the specific named service
        _wristbandM2MAuth = authServiceFactory.GetService("auth01");
    }

    public async Task<ResponseDto> GetProtectedDataAsync()
    {
        // Get the token from the M2M client (may refresh token if expired)
        var token = await _wristbandM2MAuth.GetTokenAsync();

        // Attach Bearer token to request
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/protected/data");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        
        // Call the Protected API
        var response = await _client.SendAsync(request);

        // Clear the token cache for any unauthorized errors
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            _wristbandM2MAuth.ClearToken();
        }

        // Ensure success and return response data
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ResponseDto>();
    }
}
```

## Token Caching and Refresh

The SDK automatically caches tokens in memory. On each `GetTokenAsync()` call, the cached token is returned if still valid. When it expires, a new token is fetched automatically.

### Expiration Buffer

A buffer is subtracted from the token's expiration time to ensure the token is refreshed slightly before it actually expires. The default is 60 seconds.

```csharp
// Program.cs
builder.Services.AddWristbandM2MAuth(options =>
{
    ...

    // Refresh 2 minutes before actual expiration
    options.TokenExpirationBuffer = TimeSpan.FromMinutes(2);
});
```

### Background Refresh

You can optionally enable proactive background refreshing at a fixed interval, independent of request activity:

```csharp
// Program.cs
builder.Services.AddWristbandM2MAuth(options =>
{
    ...

    // Refresh every 15 minutes
    options.BackgroundTokenRefreshInterval = TimeSpan.FromMinutes(15);
});
```

Background refresh failures don't throw or affect `GetTokenAsync()` calls. If the token is still invalid after a failed background refresh, the next `GetTokenAsync()` call fetches a new one.

<br>

## SDK Configuration Options

| Option | Type | Required | Default | Description |
| ------ | ---- | -------- | ------- | ----------- |
| `ClientId` | `string` | Yes | None | The client ID of the Wristband M2M OAuth2 Client. |
| `ClientSecret` | `string` | Yes | None | The client secret of the Wristband M2M OAuth2 Client. |
| `WristbandApplicationVanityDomain` | `string` | Yes | None | The vanity domain of the Wristband application. |
| `TokenExpirationBuffer` | `TimeSpan` | No | 60 seconds | Buffer time to subtract from the token's expiration to ensure early refresh. Minimum is `TimeSpan.Zero`. |
| `BackgroundTokenRefreshInterval` | `TimeSpan?` | No | `null` | How often the background process should refresh the access token. `null` disables background refresh. Minimum is 1 minute when a value is provided. |

## API

The `IWristbandM2MAuthService` interface provides methods for retrieving and managing access tokens for M2M authentication.


### GetTokenAsync()

This method handles the process of fetching a new token or returning a cached one when it is still valid. Makes up to 3 attempts. 5xx errors and network errors (e.g. connection failures and timeouts) are retried. It waits 100ms before the second attempt and 200ms before the third. 4xx errors fail immediately.

```csharp
var token = await wristbandM2MAuthService.GetTokenAsync();
```

### ClearToken

This method clears the currently cached access token, forcing the next request to retrieve a fresh token.

```csharp
wristbandM2MAuthService.ClearToken();
```

## Related Wristband SDKs

**[Wristband.AspNet.Auth.Jwt](https://github.com/wristband-dev/aspnet-jwt)**

This SDK can work in tandem with the Wristband ASP.NET JWT SDK for JWT validation. It handles JWT signature verification, token parsing, and JWKS key management. Refer to that GitHub repository for more information on JWT validation configuration and options.

<br/>

## Wristband ASP.NET M2M Demo App

You can check out the [Wristband ASP.NET M2M demo app](https://github.com/wristband-dev/m2m-aspnet-demo-app) to see this SDK in action. Refer to that GitHub repository for more information.

<br/>

## Questions

Reach out to the Wristband team at <support@wristband.dev> for any questions regarding this SDK.

<br/>
