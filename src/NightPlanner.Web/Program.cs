using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using NightPlanner.Web;

WebAssemblyHostBuilder builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

//The API shares the origin: nginx proxies /api to it.
Uri baseAddress = new(builder.HostEnvironment.BaseAddress);
builder.Services.AddScoped(_ =>
{
    return new HttpClient
    {
        BaseAddress = baseAddress,
    };
});

await builder.Build().RunAsync();