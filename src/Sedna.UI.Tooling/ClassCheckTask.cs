using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Build.Framework;

namespace Sedna.UI.Tooling;

/// <summary>Warns for every place an app writes a name Sedna.UI renamed or removed.</summary>
public sealed class ClassCheckTask : ITask
{
    /// <summary>A name a release renamed, or replaced with an attribute.</summary>
    public const string RenamedCode = "SEDNAUI001";

    /// <summary>A name a release removed.</summary>
    public const string RemovedCode = "SEDNAUI002";

    /// <summary>A place that may be such a name and has to be looked at.</summary>
    public const string UnclearCode = "SEDNAUI003";

    /// <inheritdoc />
    public IBuildEngine BuildEngine { get; set; } = null!;

    /// <inheritdoc />
    public ITaskHost? HostObject { get; set; }

    /// <summary>The files to read.</summary>
    [Required]
    public ITaskItem[] Files { get; set; } = [];

    /// <summary>The rename maps, one for each release that has one.</summary>
    public ITaskItem[] Maps { get; set; } = [];

    /// <summary>The class history of the installed version.</summary>
    public string? History { get; set; }

    /// <inheritdoc />
    public bool Execute()
    {
        var history = new NameHistory();
        if (!string.IsNullOrEmpty(History) && File.Exists(History))
        {
            using var stream = File.OpenRead(History!);
            history = NameHistory.Read(stream);
        }
        var names = new RenamedNames(Maps.Select(m =>
        {
            using var stream = File.OpenRead(m.GetMetadata("FullPath"));
            return RenameMap.Read(stream);
        }).ToList(), history);

        foreach (var file in Files.Select(f => f.GetMetadata("FullPath")).Distinct(StringComparer.Ordinal).Where(File.Exists))
        {
            var text = File.ReadAllText(file);
            var line = 1;
            var lineStart = 0;
            IReadOnlyList<NameFinding> found;
            try
            {
                found = NameScanner.Scan(text, file, names);
            }
            catch (InvalidDataException e)
            {
                BuildEngine.LogWarningEvent(new BuildWarningEventArgs(
                    "Sedna.UI", UnclearCode, file, 1, 1, 1, 1, "The file was not checked for old names. " + e.Message, null, nameof(ClassCheckTask)));
                continue;
            }
            foreach (var finding in found)
            {
                if (Judge(finding) is not var (code, message)) continue;
                for (var next = text.IndexOf('\n', lineStart); next >= 0 && next < finding.Start; next = text.IndexOf('\n', lineStart))
                {
                    line++;
                    lineStart = next + 1;
                }
                var column = finding.Start - lineStart + 1;
                BuildEngine.LogWarningEvent(new BuildWarningEventArgs(
                    "Sedna.UI", code, file, line, column, line, column + finding.Written.Length, message, null, nameof(ClassCheckTask)));
            }
        }
        return true;
    }

    /// <summary>The code and the message of a finding, or null for one a build says nothing about.</summary>
    internal static (string Code, string Message)? Judge(NameFinding finding)
    {
        // A name that stays and works differently cannot be told from one already changed.
        if (finding.Name.Changed) return null;
        return finding.State switch
        {
            NameState.Use when finding.Name.Removed => (RemovedCode, finding.Says),
            // The script leaves a C# member to a person.
            NameState.Use when finding.Kind == "csharp" => (RenamedCode, finding.Says),
            NameState.Use => (RenamedCode, finding.Says + " tooling/rename-classes.py in the package converts an app's files."),
            NameState.Maybe => (UnclearCode, finding.Says),
            // A prefix most current classes share as well says nothing about the old ones.
            NameState.Built when finding.Most => (UnclearCode, finding.Says),
            _ => null,
        };
    }
}
