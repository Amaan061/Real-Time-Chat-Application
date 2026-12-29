using System.Text.Json.Serialization;
using RealTimeChatApp.Hubs;
using RealTimeChatApp.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<ChatStateService>();
builder.Services.AddSignalR()
    .AddJsonProtocol(options =>
    {
        options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapHub<ChatHub>("/chathub");

app.MapGet("/health", () => Results.Ok(new { status = "healthy" }));
app.MapGet("/api/stats", (ChatStateService state) => Results.Ok(state.GetStats()));
app.MapGet("/api/rooms", (ChatStateService state) => Results.Ok(state.GetRooms()));

app.Run();
