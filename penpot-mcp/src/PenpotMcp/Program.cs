using Microsoft.Extensions.Configuration;
using PenpotMcp.Hosting;

var configuration = new ConfigurationBuilder().AddEnvironmentVariables().AddCommandLine(args).Build();
var app = PenpotMcpHost.Build(args, PenpotMcpSettings.FromEnvironment(configuration));
app.Run();
