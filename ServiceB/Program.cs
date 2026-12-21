using ServiceB.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddGrpc();
builder.Services.AddSingleton<CapacityStore>();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapGrpcService<GreeterService>();
app.MapGrpcService<CapacityGrpcService>();
app.MapControllers();

app.MapGet("/", () =>
    "Communication with gRPC endpoints must be made through a gRPC client. " +
    "To learn how to create a client, visit: " +
    "https://go.microsoft.com/fwlink/?linkid=2086909");

app.Run();