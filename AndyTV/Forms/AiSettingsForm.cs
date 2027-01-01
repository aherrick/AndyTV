using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using AndyTV.Data.Models;
using Herrick.AI;

namespace AndyTV;

// The AI that looks for commercials and what it's asked. The config box starts with the menu's pick, and changing it makes
// it your own. Blank means the pick for the config, and the default for the prompt.
sealed partial class AiSettingsForm : Form
{
    private const string HelpUrl = $"{UpdateService.RepoUrl}#-ai-settings";

    private readonly LocalConfig _config;
    private readonly string _pickedConfig;
    private readonly Func<Task<byte[]>> _takePicture;
    private readonly Func<string> _channelName;

    private readonly TextBox _aiConfig = new PasteBox { Font = new Font("Consolas", 10f) };
    private readonly TextBox _prompt = new PasteBox();
    private readonly Button _test = MakeButton("Test");

    // Three lines tall, so a long answer doesn't move the rest.
    private readonly Label _status = new() { Dock = DockStyle.Fill, Margin = new Padding(3, 10, 3, 0) };

    public AiSettingsForm(LocalConfig config, Func<Task<byte[]>> takePicture, Func<string> channelName)
    {
        _config = config;
        _pickedConfig = CommercialAi.ConfigFor(config.AiModel);
        _takePicture = takePicture;
        _channelName = channelName;

        Text = "AI Settings";
        Font = new Font("Segoe UI", 10f);
        ClientSize = new Size(700, 620);
        MinimumSize = new Size(520, 520);
        Padding = new Padding(12);
        StartPosition = FormStartPosition.CenterParent;

        _aiConfig.Text = CommercialAi.ConfigInUse(config).ReplaceLineEndings();
        _prompt.Text = (config.CommercialPrompt ?? CommercialPrompt.Default).ReplaceLineEndings();
        _status.Text = "Test sends one small picture of the channel to the AI.";
        _test.Click += async (_, _) => await Test();

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddRow(Header("AI config (Herrick.AI)", _aiConfig, _pickedConfig));
        AddRow(_aiConfig, new RowStyle(SizeType.Percent, 50));
        AddRow(Header("Prompt", _prompt, CommercialPrompt.Default));
        AddRow(_prompt, new RowStyle(SizeType.Percent, 50));
        AddRow(_status, new RowStyle(SizeType.Absolute, _status.Margin.Vertical + (Font.Height * 3)));
        AddRow(ButtonBar());
        Controls.Add(layout);
        ActiveControl = _test;

        void AddRow(Control control, RowStyle style = null)
        {
            layout.RowStyles.Add(style ?? new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(control);
        }
    }

    // A box's title, with a link that puts its default back.
    private static TableLayoutPanel Header(string title, TextBox box, string standard)
    {
        var reset = MakeLink("Reset");
        reset.LinkClicked += (_, _) => box.Text = standard.ReplaceLineEndings();

        var row = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = new Padding(0, 6, 0, 0) };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        row.Controls.Add(new Label { Text = title, AutoSize = true, Anchor = AnchorStyles.Left });
        row.Controls.Add(reset);
        return row;
    }

    private TableLayoutPanel ButtonBar()
    {
        var help = MakeLink("Help");
        help.LinkClicked += (_, _) => Process.Start(new ProcessStartInfo(HelpUrl) { UseShellExecute = true });
        help.Anchor = AnchorStyles.Left;
        var save = MakeButton("Save");
        save.Click += (_, _) => Save();
        var cancel = MakeButton("Cancel");
        CancelButton = cancel;

        var bar = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 4, Margin = new Padding(0, 6, 0, 0) };
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bar.Controls.AddRange([_test, help, save, cancel]);
        return bar;
    }

    private static Button MakeButton(string text) => new() { Text = text, AutoSize = true, Padding = new Padding(12, 6, 12, 6) };

    private static LinkLabel MakeLink(string text) =>
        new()
        {
            Text = text,
            AutoSize = true,
            LinkBehavior = LinkBehavior.HoverUnderline,
            LinkColor = SystemColors.GrayText,
            ActiveLinkColor = SystemColors.ControlText,
        };

    // Tries what's in the boxes, saved or not.
    private async Task Test()
    {
        if (CreateAi() is not { } ai)
        {
            return;
        }

        _test.Enabled = false;
        _status.Text = "Asking the AI\u2026";
        try
        {
            _status.Text = await _takePicture() is { } picture
                ? await Ask(ai, picture)
                : "There's no picture to send. Play a channel, then try again.";
        }
        catch (Exception ex)
        {
            _status.Text = $"No answer: {ex.Message}. If it uses Claude Code or Codex, check that it's installed and signed in.";
        }
        finally
        {
            _test.Enabled = true;
        }
    }

    private async Task<string> Ask(CommercialAi ai, byte[] picture)
    {
        var (answer, _, result, took) = await ai.AskAsync(picture, _channelName());
        var status = $"Said \u201c{answer.ToString().ToLowerInvariant()}\u201d in {took.TotalSeconds:0.0} s: {CommercialAi.Describe(result)}.";
        // Why an earlier choice in the config didn't answer, such as a plan that isn't signed in.
        var passedOver = result.Attempts.SkipLast(1).Select(a => $"{a.Id} ({a.Status})").ToList();
        return passedOver.Count > 0 ? $"{status} Tried first: {string.Join(", ", passedOver)}." : status;
    }

    private void Save()
    {
        if (CreateAi() is null)
        {
            return;
        }
        if (Changed(_aiConfig, _pickedConfig) is { } own)
        {
            _config.AiConfig = own;
            _config.AiModel = null;
        }
        else if (CommercialAi.UsesOwnConfig(_config))
        {
            _config.AiConfig = null;
        }
        _config.CommercialPrompt = Changed(_prompt, CommercialPrompt.Default);
        DialogResult = DialogResult.OK;
    }

    // Null, after saying why, when the config won't work.
    private CommercialAi CreateAi()
    {
        try
        {
            return new CommercialAi(Changed(_aiConfig, _pickedConfig) ?? _pickedConfig, Changed(_prompt, CommercialPrompt.Default));
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            // The JSON reader counts lines from 0.
            var reason = JsonPositionRegex().Replace(ex.Message, m => $" (line {int.Parse(m.Groups[1].Value) + 1})");
            _status.Text = $"The AI config won't work: {reason}";
            _aiConfig.Focus();
            return null;
        }
    }

    [GeneratedRegex(@" LineNumber: (\d+) \| BytePositionInLine: \d+\.")]
    private static partial Regex JsonPositionRegex();

    // Null for a box that's blank or still the default, so whoever didn't change it gets a later version's default.
    private static string Changed(TextBox box, string standard)
    {
        var text = box.Text.Trim();
        return text.Length == 0 || text == standard.ReplaceLineEndings() ? null : text;
    }

    // Text pasted from anywhere keeps its lines: a Windows text box only breaks them at CRLF.
    private sealed class PasteBox : TextBox
    {
        private const int WM_PASTE = 0x0302;

        public PasteBox()
        {
            Dock = DockStyle.Fill;
            Multiline = true;
            AcceptsReturn = true;
            ScrollBars = ScrollBars.Vertical;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_PASTE && Clipboard.ContainsText())
            {
                Paste(Clipboard.GetText().ReplaceLineEndings());
                return;
            }
            base.WndProc(ref m);
        }
    }
}
