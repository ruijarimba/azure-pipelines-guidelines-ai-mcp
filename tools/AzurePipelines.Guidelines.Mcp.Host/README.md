# AzurePipelines.Guidelines.Mcp.Host

This project is the executable entry point for the Azure Pipelines Guidelines MCP server. It exposes the guideline catalog and YAML analysis logic as [Model Context Protocol](https://modelcontextprotocol.io/introduction) (MCP) tools and resources.

## What this project is

The host is a thin wrapper built on the [official C# MCP SDK](https://github.com/modelcontextprotocol/csharp-sdk). It starts the MCP server, chooses a transport, and then gets out of the way. The actual MCP tools, resources, rules, and parsing live in the `src/` class libraries.

## What you need to know before running

The host supports two transport modes. You must pick the one that matches how your MCP client connects.

| Transport | When to use it | How messages travel |
| --- | --- | --- |
| **stdio** | A local MCP client launches the process. This includes Docker and editor integrations that start a command. | Over `stdin` and `stdout`. All logs go to `stderr` so they do not corrupt the protocol. |
| **HTTP transport** | A client connects to an already-running server. This includes local debugging and remote hosting. | HTTP at `/mcp`. MCP 2.0 serves the modern Streamable HTTP transport here by default, while the legacy HTTP+SSE path remains available for compatibility when the host is used in a trusted local-debugging workflow. |

The executable defaults to **stdio**. This default supports process-launching clients; it is not a general preference over HTTP. The **Debug** launch profile is the Visual Studio-friendly entry point for the HTTP transport and starts the host on the same `/mcp` endpoint. The older **SSE** profile remains available as a compatibility alias for existing workflows.

The HTTP endpoint serves protocol 2026-07-28 statelessly and keeps sessions for older clients. Browser requests must use the matching localhost origin or an origin listed in `MCP_ALLOWED_ORIGINS`, separated by commas. Requests without an `Origin` header are accepted. Origin validation is not authentication; protect hosted endpoints with HTTPS, authentication, authorization, rate limits, and network controls. Legacy HTTP+SSE is intended only for trusted clients.

## Container runtime

The Docker image uses `mcr.microsoft.com/dotnet/aspnet:11.0-alpine`, not `mcr.microsoft.com/dotnet/runtime:11.0`. This is required because the host references `ModelContextProtocol.AspNetCore` for the HTTP transport. That package requires the `Microsoft.AspNetCore.App` shared framework. Alpine keeps the image smaller while retaining that shared framework.

.NET checks required shared frameworks when the process starts. It does this even when you run the host in `stdio` mode. The smaller `runtime` image does not include `Microsoft.AspNetCore.App`, so the process would exit before it could start the stdio server.

The project intentionally publishes **one ASP.NET runtime image** for both `stdio` and HTTP.

The container runs as numeric non-root UID `1001`. Alpine does not include the Debian user-management utilities used to create a named user in the previous image.

| Image approach | Result | Maintenance cost |
| --- | --- | --- |
| One `aspnet` image | Supports `stdio`, HTTP, Streamable HTTP, legacy SSE compatibility, and hosted deployments. | One build, test path, image tag, publish step, and set of user instructions. |
| Two images based on `runtime` and `aspnet` | A smaller stdio-only image plus a separate HTTP image. | Two builds, test paths, image tags, publish steps, version checks, and sets of user instructions. |

Using the base `runtime` image would require removing or splitting the HTTP features. The project keeps one image so every supported transport runs from the same tested executable.

## Build the host

From the repository root:

```powershell
dotnet build tools/AzurePipelines.Guidelines.Mcp.Host/AzurePipelines.Guidelines.Mcp.Host.csproj -c Release
```

## Validate the Docker image build

The Dockerfile restores the complete solution and runs the full test suite before it publishes the MCP host. Test projects and test results stay in the intermediate build stage and are not copied into the final runtime image.

From the repository root, build the local image with:

```powershell
pwsh ./scripts/build-mcp-image.ps1
```

The image is created only when the solution tests pass. Use `publish-mcp-image.ps1` when you are ready to publish a multi-architecture image to Docker Hub. The publish script runs Dockerfile build checks before login, then shows Docker Scout vulnerability summaries and details after the push. Use `-ShowSbom` to print the complete published SBOM; otherwise the script verifies the SBOM without printing the full package list.

```powershell
pwsh ./scripts/publish-mcp-image.ps1 -ShowSbom
```

## Run in stdio mode

### From the command line

This is how Docker and editor integrations start the server:

```powershell
dotnet run --project tools/AzurePipelines.Guidelines.Mcp.Host -- --transport stdio
```

### From Visual Studio with stdio

1. Set **AzurePipelines.Guidelines.Mcp.Host** as the startup project.
2. Select the **stdio** launch profile in the toolbar.
3. Press `F5`.

## Run the HTTP transport

The HTTP transport lets you debug live MCP requests from Visual Studio while a supported client connects to the server over HTTP.

### From Visual Studio with HTTP

1. Set **AzurePipelines.Guidelines.Mcp.Host** as the startup project.
2. Select the **Debug** launch profile in the toolbar.
3. Press `F5`.

The **Debug** profile is the recommended path for local debugging from Visual Studio. The older **SSE** profile remains available as a compatibility alias.

The launch profile binds the server to `http://localhost:5050`. The MCP endpoint is at:

```text
http://localhost:5050/mcp
```

### Why the launch profile matters

The `applicationUrl` value in `launchSettings.json` is injected when you choose an HTTP launch profile, such as **Debug** or **SSE**. If you start the project without one of those profiles, ASP.NET Core falls back to its default URL (typically port `5000`). Always select an HTTP profile when debugging over the HTTP transport.

### From the command line for quick testing

```powershell
dotnet run --project tools/AzurePipelines.Guidelines.Mcp.Host --launch-profile Debug -- --transport sse
```

You can also pass `--urls` explicitly:

```powershell
dotnet run --project tools/AzurePipelines.Guidelines.Mcp.Host -- --transport sse --urls "http://localhost:5050"
```

## Connect a client to the HTTP endpoint

Add a server entry to your user `mcp.json`:

```json
{
  "servers": {
    "adog-sse-debug": {
      "type": "http",
      "url": "http://localhost:5050/mcp"
    }
  }
}
```

Then start the host with the **Debug** launch profile. A client version that supports the HTTP transport will list the available tools and resources once the server is running.

## Switch transport with an environment variable

If you cannot use command line arguments, set `MCP_TRANSPORT`:

```powershell
$env:MCP_TRANSPORT = "SSE"
dotnet run --project tools/AzurePipelines.Guidelines.Mcp.Host
```

The command line flag `--transport` takes priority over the environment variable.

## Logging behavior

- In **stdio** mode, all logs are written to `stderr`. `stdout` is reserved for MCP traffic.
- In **HTTP** mode, logs are written to `stderr` by default and are visible in the Visual Studio
  debug output.

If you see no startup logs, check that the log level is set to `Information` or lower.

### Discovery response diagnostics

Set `MCP_LOG_RESPONSES=true` only when troubleshooting what this server advertises to an MCP
client. The setting is disabled by default. When enabled, it writes the following completed
JSON-RPC discovery responses to `stderr`, so they can be inspected in the MCP client console or
Visual Studio debug output:

- `initialize`
- `server/discover`
- `tools/list`
- `resources/list`
- `resources/templates/list`
- `prompts/list`

For example, in PowerShell before starting the **Debug** profile:

```powershell
$env:MCP_LOG_RESPONSES = "true"
dotnet run --project tools/AzurePipelines.Guidelines.Mcp.Host --launch-profile Debug -- --transport sse
```

The diagnostic hook runs at the SDK's outgoing JSON-RPC message boundary. This is intentional:
it records the exact result object generated by the MCP server without replacing the SDK's
attribute-based discovery handlers. It marks allowlisted requests in their own message context and
logs only their successful responses. Reused request IDs do not correlate unrelated responses.

Payloads are capped at 32 KiB to keep the console usable. Do not enable this setting by default in
shared or production environments: discovery metadata still identifies the installed server and
its available capabilities. Remove the environment variable or set it to `false` when finished.
