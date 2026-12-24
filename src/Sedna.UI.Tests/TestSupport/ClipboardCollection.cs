namespace Sedna.UI.Tests.TestSupport;

/// <summary>
/// The system clipboard is one per machine and Chromium reads and writes it for real, so two classes that copy and read
/// back in parallel read each other's text. Every class that writes or reads the clipboard is in this collection, which
/// xUnit runs one class at a time; <c>ClipboardCollectionTests</c> fails on one that is not.
/// </summary>
[CollectionDefinition(Name)]
public sealed class ClipboardCollection
{
    public const string Name = "Clipboard";
}
