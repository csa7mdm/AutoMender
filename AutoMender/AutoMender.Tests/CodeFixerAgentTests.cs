using Xunit;
using AutoMender.Core;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace AutoMender.Tests
{
    public class CodeFixerAgentTests
    {
        [Fact]
        public async Task CompileCheck_ShouldReturnError_ForInvalidCode()
        {
            // Arrange
            // We can pass null for configService as CompileCheck doesn't use it
            var agent = new CodeFixerAgent(null); 
            string badCode = "public class Test { void Method() { int x = ; } }";

            // Act
            var result = await agent.CompileCheck(badCode);

            // Assert
            Assert.Contains("Compilation Failed", result);
            Assert.Contains("CS1525", result); // Expected Roslyn error code for invalid expression
        }

        [Fact]
        public async Task CompileCheck_ShouldReturnSuccess_ForValidCode()
        {
            // Arrange
            var agent = new CodeFixerAgent(null);
            string goodCode = "public class Test { void Method() { int x = 5; } }";

            // Act
            var result = await agent.CompileCheck(goodCode);

            // Assert
            Assert.Contains("Compilation Success", result);
        }

        [Fact]
        public async Task FixCode_ShouldSendErrorAndSourceToTheModel()
        {
            // Arrange: a local stand-in for the AI provider that records the request
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            var url = $"http://localhost:{((IPEndPoint)probe.LocalEndpoint).Port}/";
            probe.Stop();
            using var server = new HttpListener();
            server.Prefixes.Add(url);
            server.Start();
            var received = Task.Run(async () =>
            {
                var context = await server.GetContextAsync();
                var body = await new StreamReader(context.Request.InputStream).ReadToEndAsync();
                var reply = Encoding.UTF8.GetBytes("""{"id":"1","object":"chat.completion","created":1,"model":"m","choices":[{"index":0,"finish_reason":"stop","message":{"role":"assistant","content":"fixed"}}]}""");
                context.Response.ContentType = "application/json";
                await context.Response.OutputStream.WriteAsync(reply);
                context.Response.Close();
                return body;
            });
            var config = new ConfigurationService();
            config.UpdateSettings(new AISettings { ApiKey = "test", ModelId = "m", BaseUrl = url });

            // Act
            var result = await new CodeFixerAgent(config).FixCode("List<string> items = null;", "NullReferenceException: boom");

            // Assert
            Assert.Equal("fixed", result);
            using var request = JsonDocument.Parse(await received);
            var prompt = request.RootElement.GetProperty("messages")[0].GetProperty("content").ToString();
            Assert.Contains("NullReferenceException: boom", prompt);
            Assert.Contains("List<string> items = null;", prompt);
        }
    }
}
