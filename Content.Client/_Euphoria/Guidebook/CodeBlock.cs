using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text;
using Content.Client._Floof.NebulaComputing.UI;
using Content.Client.Guidebook.Richtext;
using Content.Client.Resources;
using Content.Client.Stylesheets;
using JetBrains.Annotations;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._Euphoria.Guidebook;

/// <summary>
///     A block of monospaced and outlined text for code examples.
///     Every paragraph inside the tag becomes one line of code, so lines have to be separated by blank lines.<br/><br/>
///
///     Raw indents are NOT preserved. However, when processing text, this tag will remove leading pipe characters (|)
///     from every line, keeping all indentation after those characters. This can be used to correctly indent code.
/// </summary>
[UsedImplicitly]
public sealed class CodeBlock : PanelContainer, IDocumentTag
{
    private bool _processed;

    public bool TryParseTag(Dictionary<string, string> args, [NotNullWhen(true)] out Control? control)
    {
        HorizontalExpand = true;
        Margin = new(0, 0, 0, 15);
        control = this;

        PanelOverride = new StyleBoxFlat
        {
            BackgroundColor = Color.FromHex("#15181F"),
            BorderColor = Color.FromHex("#373C48"),
            BorderThickness = new(1),
        };

        return true;
    }

    protected override void EnteredTree()
    {
        base.EnteredTree();
        if (_processed)
            return;

        // Assuming each child is a RichTextLabel (just text). We remove the rich text labels and replace them with regular text.
        _processed = true;
        var text = new StringBuilder();
        foreach (var child in Children.ToArray())
        {
            if (child is not RichTextLabel label)
                continue;

            if (text.Length > 0)
                text.Append('\n');

            foreach (var node in label.Nodes)
            {
                if (node.Name == null && node.Value.StringValue is { } value)
                    text.Append(value);
            }
        }

        foreach (var child in Children.ToArray())
            RemoveChild(child);

        // Remove trailing pipe characters from the start of each line
        var cleanLines = text.ToString().Split('\n').Select(it => it.Trim().TrimStart('|'));
        var cleanText = string.Join('\n', cleanLines);

        var cache = IoCManager.Resolve<IResourceCache>();
        var codeblock = new CodeEditor()
        {
            Text = cleanText,
            FontOverride = cache.GetFont("/EngineFonts/NotoSans/NotoSansMono-Regular.ttf", 12),
            RuneColorProvider = null, // TODO
            Editable = false,
        };
        AddChild(codeblock);
    }
}
