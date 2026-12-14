using AndyTV.Data.Services;
using AndyTV.Web;
using AndyTV.Web.Services;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddScoped<IStorageProvider, BlazorStorageProvider>();
builder.Services.AddScoped<PlaylistService>();
builder.Services.AddScoped<ChannelManagerService>();
builder.Services.AddScoped<RecentChannelService>();

await builder.Build().RunAsync();