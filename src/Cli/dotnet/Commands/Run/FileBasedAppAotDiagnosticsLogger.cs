// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Text.RegularExpressions;
using Microsoft.Build.Framework;

namespace Microsoft.DotNet.Cli.Commands.Run;

/// <summary>
/// Detects diagnostics that are likely caused by <c>PublishAot=true</c>,
/// which file-based apps have enabled by default.
/// Used to show a hint to users who are not aware of that default.
/// </summary>
internal sealed partial class FileBasedAppAotDiagnosticsLogger : ILogger
{
    private volatile bool _detected;

    public bool Detected => _detected;

    public LoggerVerbosity Verbosity { get; set; } = LoggerVerbosity.Quiet;

    public string? Parameters { get; set; }

    public void Initialize(IEventSource eventSource)
    {
        eventSource.ErrorRaised += (_, e) => OnDiagnostic(e.Code, e.Message);
        eventSource.WarningRaised += (_, e) => OnDiagnostic(e.Code, e.Message);
    }

    public void Shutdown() { }

    private void OnDiagnostic(string? code, string? message)
    {
        if (!_detected && IsAotRelated(code, message))
        {
            _detected = true;
        }
    }

    /// <summary>
    /// Scans textual compiler output (e.g., <c>Program.cs(1,1): warning IL3050: ...</c>) for AOT-related diagnostics.
    /// </summary>
    internal static bool ContainsAotRelatedDiagnostics(string compilerOutput)
    {
        foreach (Match match in CompilerDiagnosticRegex().Matches(compilerOutput))
        {
            if (IsAotRelated(match.Groups["code"].Value, message: null))
            {
                return true;
            }
        }

        return false;
    }

    [GeneratedRegex(@"\b(?:warning|error) (?<code>[A-Za-z]+\d+)\s*:", RegexOptions.CultureInvariant)]
    private static partial Regex CompilerDiagnosticRegex();

    internal static bool IsAotRelated(string? code, string? message)
    {
        if (string.IsNullOrEmpty(code))
        {
            return false;
        }

        // SDK diagnostics about native AOT (or trimming, which PublishAot implies) being unsupported.
        if (code is "NETSDK1195" or "NETSDK1196" or "NETSDK1203" or "NETSDK1204" or "NETSDK1207" or "NETSDK1210")
        {
            return true;
        }

        // Trim and AOT analyzer warnings (IL2xxx, IL3xxx), enabled by PublishAot.
        if (code.Length == 6 && code.StartsWith("IL", StringComparison.Ordinal) && code[2] is '2' or '3' &&
            char.IsAsciiDigit(code[3]) && char.IsAsciiDigit(code[4]) && char.IsAsciiDigit(code[5]))
        {
            return true;
        }

        // NuGet diagnostics (e.g., NU1100 unable to resolve, NU1101 package not found, NU1903 vulnerable package)
        // about packages that are referenced implicitly because of PublishAot.
        if (code.StartsWith("NU", StringComparison.Ordinal) && message is not null &&
            (message.Contains("Microsoft.DotNet.ILCompiler", StringComparison.OrdinalIgnoreCase) ||
             message.Contains("Microsoft.NET.ILLink.Tasks", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        return false;
    }
}
