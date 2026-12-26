#!/usr/bin/env -S dotnet --
#:property TargetFramework=net11.0
#:property AssemblyName=board
#:property PublishAot=true
#:property InvariantGlobalization=true
#:property ImplicitUsings=enable
#:property Nullable=enable
#:property LangVersion=preview
#:package Hex1b@0.176.0
#:package ModelContextProtocol@2.5.0
#:package Tomlyn@2.11.6
#:package Microsoft.Extensions.Hosting@11.0.0
#:include src/App.cs
#:include src/CodexTurnSettings.cs
#:include src/Dashboard.cs
#:include src/Doctor.cs
#:include src/Hooks.cs
#:include src/HostLoad.cs
#:include src/Json.cs
#:include src/Logo.cs
#:include src/McpHost.cs
#:include src/Models.cs
#:include src/Names.cs
#:include src/Png.cs
#:include src/Navigation.cs
#:include src/Protocol.cs
#:include src/Replay.cs
#:include src/Setup.cs
#:include src/Splash.cs
#:include src/Store.cs
#:include src/TerminalCell.cs
#:include src/Version.cs

return await BoardApp.RunAsync(args);
