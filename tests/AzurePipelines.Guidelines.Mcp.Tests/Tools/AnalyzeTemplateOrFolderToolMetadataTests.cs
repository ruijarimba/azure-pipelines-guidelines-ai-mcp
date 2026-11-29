using System.ComponentModel;
using System.IO.Pipelines;
using System.Reflection;
using AzurePipelines.Guidelines.Analysis;
using AzurePipelines.Guidelines.Core;
using AzurePipelines.Guidelines.Mcp.Tools;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using NSubstitute;
using Xunit;

namespace AzurePipelines.Guidelines.Mcp.Tests.Tools;

public sealed class AnalyzeTemplateOrFolderToolMetadataTests
{
    [Fact]
    public void AnalyzeTemplateAsync_Metadata_ShouldIdentifyAzurePipelinesTemplateGuidelines()
    {
        // Arrange
        MethodInfo? method = typeof(AnalyzeTemplateOrFolderTool).GetMethod(
            "AnalyzeTemplateAsync",
            BindingFlags.Instance | BindingFlags.NonPublic);

        // Act
        McpServerToolAttribute? tool = method?.GetCustomAttribute<McpServerToolAttribute>();
        DescriptionAttribute? description = method?.GetCustomAttribute<DescriptionAttribute>();

        // Assert
        tool?.Name.Should().Be("analyze_template_or_folder");
        tool?.Title.Should().Be("Analyze Azure Pipelines YAML pipelines and templates");
        description?.Description.Should().Contain("Azure Pipelines YAML");
        description?.Description.Should().Contain("reusable step, job, stage, or variable templates");
    }

    [Fact]
    public async Task AnalyzeTemplateAsync_GivenCancelledRequest_ShouldStopBeforeParsing()
    {
        // Arrange
        IPipelineParser parser = Substitute.For<IPipelineParser>();
        AnalyzeTemplateOrFolderTool sut = new(
            parser, Substitute.For<IPipelineAnalyser>(), new PipelinePathResolver(), Substitute.For<IGuidelineRepository>());
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();

        // Act
        Func<Task> act = () => sut.AnalyzeTemplateAsync(yaml: "steps: []", cancellationToken: cancellation.Token);

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
        parser.DidNotReceive().Parse(Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task AnalyzeTemplateAsync_GivenInlineYaml_ShouldPassCancellationToAnalyser()
    {
        // Arrange
        IPipelineParser parser = Substitute.For<IPipelineParser>();
        PipelineDocument document = new("(inline)", "steps: []", [], [], [], [], []);
        parser.Parse(Arg.Any<string>(), Arg.Any<string>()).Returns(document);
        IPipelineAnalyser analyser = Substitute.For<IPipelineAnalyser>();
        analyser.AnalyseAsync(document, Arg.Any<AnalysisOptions>(), Arg.Any<CancellationToken>())
            .Returns(new AnalysisResult(document, []));
        AnalyzeTemplateOrFolderTool sut = new(parser, analyser, new PipelinePathResolver(), Substitute.For<IGuidelineRepository>());
        using CancellationTokenSource cancellation = new();

        // Act
        await sut.AnalyzeTemplateAsync(yaml: "steps: []", cancellationToken: cancellation.Token);

        // Assert
        await analyser.Received(1).AnalyseAsync(document, Arg.Any<AnalysisOptions>(), cancellation.Token);
    }

    [Fact]
    public async Task AnalyzeTemplateAsync_GivenMcpCancellation_ShouldCancelRunningAnalyser()
    {
        // Arrange
        IPipelineParser parser = Substitute.For<IPipelineParser>();
        PipelineDocument document = new("(inline)", "steps: []", [], [], [], [], []);
        parser.Parse(Arg.Any<string>(), Arg.Any<string>()).Returns(document);
        IPipelineAnalyser analyser = Substitute.For<IPipelineAnalyser>();
        TaskCompletionSource<CancellationToken> started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        analyser.AnalyseAsync(document, Arg.Any<AnalysisOptions>(), Arg.Any<CancellationToken>())
            .Returns(call => WaitForCancellationAsync(started, call.ArgAt<CancellationToken>(2)));
        AnalyzeTemplateOrFolderTool tool = new(parser, analyser, new PipelinePathResolver(), Substitute.For<IGuidelineRepository>());
        MethodInfo method = typeof(AnalyzeTemplateOrFolderTool).GetMethod(
            "AnalyzeTemplateAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
        McpServerOptions options = new()
        {
            ToolCollection = [McpServerTool.Create(method, tool)]
        };
        Pipe clientToServer = new();
        Pipe serverToClient = new();
        await using StreamServerTransport transport = new(clientToServer.Reader.AsStream(), serverToClient.Writer.AsStream());
        await using McpServer server = McpServer.Create(transport, options);
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(15));
        Task serverTask = server.RunAsync(timeout.Token);
        StreamClientTransport clientTransport = new(clientToServer.Writer.AsStream(), serverToClient.Reader.AsStream());
        await using McpClient client = await McpClient.CreateAsync(clientTransport, cancellationToken: timeout.Token);
        using CancellationTokenSource cancellation = new();

        // Act
        Task<CallToolResult> call = client.CallToolAsync(
            "analyze_template_or_folder", new Dictionary<string, object?> { ["yaml"] = "steps: []" },
            cancellationToken: cancellation.Token).AsTask();
        CancellationToken serverToken = await started.Task.WaitAsync(timeout.Token);
        TaskCompletionSource cancelled = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using CancellationTokenRegistration registration = serverToken.Register(() => cancelled.TrySetResult());
        await cancellation.CancelAsync();
        await cancelled.Task.WaitAsync(timeout.Token);

        // Assert
        Func<Task> act = async () => await call;
        await act.Should().ThrowAsync<OperationCanceledException>();
        serverToken.IsCancellationRequested.Should().BeTrue();
        await timeout.CancelAsync();
        await serverTask;
    }

    [Fact]
    public async Task AnalyzeTemplateAsync_GivenHttpCancellation_ShouldCancelRunningAnalyser()
    {
        // Arrange
        IPipelineParser parser = Substitute.For<IPipelineParser>();
        PipelineDocument document = new("(inline)", "steps: []", [], [], [], [], []);
        parser.Parse(Arg.Any<string>(), Arg.Any<string>()).Returns(document);
        IPipelineAnalyser analyser = Substitute.For<IPipelineAnalyser>();
        TaskCompletionSource<CancellationToken> started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        analyser.AnalyseAsync(document, Arg.Any<AnalysisOptions>(), Arg.Any<CancellationToken>())
            .Returns(call => WaitForCancellationAsync(started, call.ArgAt<CancellationToken>(2)));
        AnalyzeTemplateOrFolderTool tool = new(parser, analyser, new PipelinePathResolver(), Substitute.For<IGuidelineRepository>());
        MethodInfo method = typeof(AnalyzeTemplateOrFolderTool).GetMethod(
            "AnalyzeTemplateAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddMcpServer()
            .WithTools([McpServerTool.Create(method, tool)])
            .WithHttpTransport(options => options.SessionMode = HttpServerSessionMode.StatefulForInitializeClients);
        await using WebApplication app = builder.Build();
        app.MapMcp("/mcp");
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(15));
        await app.StartAsync(timeout.Token);
        Uri endpoint = new($"{app.Urls.Single()}/mcp");
        await using HttpClientTransport clientTransport = new(new HttpClientTransportOptions { Endpoint = endpoint });
        await using McpClient client = await McpClient.CreateAsync(clientTransport, cancellationToken: timeout.Token);
        using CancellationTokenSource cancellation = new();

        // Act
        Task<CallToolResult> call = client.CallToolAsync(
            "analyze_template_or_folder", new Dictionary<string, object?> { ["yaml"] = "steps: []" },
            cancellationToken: cancellation.Token).AsTask();
        CancellationToken serverToken = await started.Task.WaitAsync(timeout.Token);
        TaskCompletionSource cancelled = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using CancellationTokenRegistration registration = serverToken.Register(() => cancelled.TrySetResult());
        await cancellation.CancelAsync();
        await cancelled.Task.WaitAsync(timeout.Token);

        // Assert
        Func<Task> act = async () => await call;
        await act.Should().ThrowAsync<OperationCanceledException>();
        serverToken.IsCancellationRequested.Should().BeTrue();
        await app.StopAsync(timeout.Token);
    }

    private static async Task<AnalysisResult> WaitForCancellationAsync(
        TaskCompletionSource<CancellationToken> started, CancellationToken cancellationToken)
    {
        started.SetResult(cancellationToken);
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        throw new InvalidOperationException("The analyser must be cancelled.");
    }
}
