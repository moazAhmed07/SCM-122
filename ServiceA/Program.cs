using CoreWCF;
using CoreWCF.Channels;
using CoreWCF.Configuration;
using CoreWCF.Description;
using Grpc.Core;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Scm.Capacity.V1;
using ServiceA.Models;
using ServiceA.Services;
using ServiceA.Soap;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

var useHttpSoapForDocker =
    builder.Configuration.GetValue<bool>("Docker:UseHttpSoap");

var jwtIssuer = builder.Configuration["Jwt:Issuer"]
    ?? throw new InvalidOperationException("JWT issuer is missing.");

var jwtAudience = builder.Configuration["Jwt:Audience"]
    ?? throw new InvalidOperationException("JWT audience is missing.");

var jwtKeySetting = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("JWT signing key is missing.");

var jwtKey = Convert.FromBase64String(jwtKeySetting);

builder.Services.AddControllers();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(jwtKey),

            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,

            ValidateAudience = true,
            ValidAudience = jwtAudience,

            ValidateLifetime = true,
            RequireExpirationTime = true,
            ClockSkew = TimeSpan.Zero
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddSingleton<BookingStore>();
builder.Services.AddSingleton<WebSocketSubscriptionManager>();
builder.Services.AddSingleton<AvailabilitySoapService>();

builder.Services.AddGrpcClient<CapacityService.CapacityServiceClient>(options =>
{
    options.Address = new Uri(
        builder.Configuration["ServiceB:Address"] ?? "https://localhost:7106");
});

builder.Services.AddOpenApi();
builder.Services.AddSwaggerGen();

builder.Services
    .AddServiceModelServices()
    .AddServiceModelMetadata();

builder.Services.AddSingleton<
    IServiceBehavior,
    UseRequestHeadersForMetadataAddressBehavior>();

var app = builder.Build();

app.UseWebSockets();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers().RequireAuthorization();

app.Map("/ws", async context =>
{
    if (!context.WebSockets.IsWebSocketRequest)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        return;
    }

    var authResult = await context.AuthenticateAsync(
        JwtBearerDefaults.AuthenticationScheme);

    if (!authResult.Succeeded || authResult.Principal is null)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.Headers.WWWAuthenticate = "Bearer";
        return;
    }

    context.User = authResult.Principal;

    var subscriptions = context.RequestServices
        .GetRequiredService<WebSocketSubscriptionManager>();

    var capacityClient = context.RequestServices
        .GetRequiredService<CapacityService.CapacityServiceClient>();

    using var socket = await context.WebSockets.AcceptWebSocketAsync();
    var cancellationToken = context.RequestAborted;

    Guid? subscriberId = null;
    string? resourceId = null;

    async Task SendJsonAsync(object message)
    {
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));

        await socket.SendAsync(
            new ArraySegment<byte>(bytes),
            WebSocketMessageType.Text,
            endOfMessage: true,
            cancellationToken);
    }

    async Task SendErrorAsync(string message)
    {
        await SendJsonAsync(new
        {
            type = "error",
            message
        });

        if (socket.State == WebSocketState.Open)
        {
            await socket.CloseOutputAsync(
                WebSocketCloseStatus.PolicyViolation,
                message,
                CancellationToken.None);
        }
    }

    try
    {
        var buffer = new byte[4096];
        using var messageStream = new MemoryStream();

        WebSocketReceiveResult received;

        do
        {
            received = await socket.ReceiveAsync(
                new ArraySegment<byte>(buffer),
                cancellationToken);

            if (received.MessageType == WebSocketMessageType.Close)
            {
                if (socket.State == WebSocketState.CloseReceived)
                {
                    await socket.CloseOutputAsync(
                        WebSocketCloseStatus.NormalClosure,
                        "Connection closed.",
                        CancellationToken.None);
                }

                return;
            }

            if (received.MessageType != WebSocketMessageType.Text)
            {
                await SendErrorAsync(
                    "Send the subscription as a JSON text message.");
                return;
            }

            messageStream.Write(buffer, 0, received.Count);
        }
        while (!received.EndOfMessage);

        WebSocketSubscribeRequest? request;

        try
        {
            request = JsonSerializer.Deserialize<WebSocketSubscribeRequest>(
                messageStream.ToArray(),
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
        }
        catch (JsonException)
        {
            await SendErrorAsync(
                "The subscription message is not valid JSON.");
            return;
        }

        if (request is null ||
            !string.Equals(
                request.Type,
                "subscribe",
                StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(request.ResourceId))
        {
            await SendErrorAsync(
                "Send type 'subscribe' and a resourceId.");
            return;
        }

        try
        {
            await capacityClient.GetAvailabilityAsync(
                new AvailabilityRequest
                {
                    ResourceId = request.ResourceId
                },
                cancellationToken: cancellationToken);
        }
        catch (RpcException exception)
            when (exception.StatusCode == StatusCode.NotFound)
        {
            await SendErrorAsync("Invalid resource ID.");
            return;
        }

        resourceId = request.ResourceId;
        subscriberId = subscriptions.Subscribe(resourceId, socket);

        await SendJsonAsync(new
        {
            type = "ack",
            resourceId,
            message = "Subscription successful."
        });

        while (socket.State == WebSocketState.Open)
        {
            var nextMessage = await socket.ReceiveAsync(
                new ArraySegment<byte>(buffer),
                cancellationToken);

            if (nextMessage.MessageType == WebSocketMessageType.Close)
            {
                if (socket.State == WebSocketState.CloseReceived)
                {
                    await socket.CloseOutputAsync(
                        WebSocketCloseStatus.NormalClosure,
                        "Connection closed.",
                        CancellationToken.None);
                }

                break;
            }
        }
    }
    finally
    {
        if (subscriberId.HasValue && resourceId is not null)
        {
            subscriptions.Unsubscribe(resourceId, subscriberId.Value);
        }
    }
});

app.UseServiceModel(serviceBuilder =>
{
    var soapSecurityMode = useHttpSoapForDocker
        ? BasicHttpSecurityMode.None
        : BasicHttpSecurityMode.Transport;

    serviceBuilder
        .AddService<AvailabilitySoapService>()
        .AddServiceEndpoint<
            AvailabilitySoapService,
            IAvailabilitySoapService>(
                new BasicHttpBinding(soapSecurityMode),
                "/soap/availability");
});

var metadata = app.Services.GetRequiredService<ServiceMetadataBehavior>();
metadata.HttpsGetEnabled = !useHttpSoapForDocker;
metadata.HttpGetEnabled = useHttpSoapForDocker;

app.Run();