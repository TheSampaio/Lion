using Lion.Mcp;
using Lion.Mcp.Protocol;

// Standard output carries the protocol and nothing else. Anything written through Console is diverted to
// standard error, so a stray diagnostic can never corrupt a message the client is parsing.
Stream protocolOut = Console.OpenStandardOutput();
Console.SetOut(Console.Error);

ServerOptions options;
try
{
	options = ServerOptions.Parse(args, Environment.CurrentDirectory, AppContext.BaseDirectory);
}
catch (ArgumentException exception)
{
	Console.Error.WriteLine($"lion-mcp: {exception.Message}");
	Console.Error.WriteLine(ServerOptions.Usage);
	return 2;
}

using var context = new LionContext(options);
var server = new McpServer(ToolCatalog.Create(context), Console.OpenStandardInput(), protocolOut, Instructions.Text);
await server.RunAsync(CancellationToken.None);
return 0;
