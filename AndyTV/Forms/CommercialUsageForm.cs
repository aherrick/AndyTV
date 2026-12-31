using System.Globalization;

namespace AndyTV;

// What the checks for commercials used in the last 7 days, a row for each AI and effort.
sealed class CommercialUsageForm : Form
{
    public CommercialUsageForm(List<CommercialUse> uses)
    {
        Text = "Commercial AI Usage";
        Font = new Font("Segoe UI", 10f);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(12);

        var close = new Button { Text = "Close", AutoSize = true, Padding = new Padding(12, 6, 12, 6), Anchor = AnchorStyles.Right };
        CancelButton = close;

        var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1 };
        if (uses.Count == 0)
        {
            layout.Controls.Add(Cell("Nothing in the last 7 days. While Mute Commercials is on, what it uses is added up here."));
        }
        else
        {
            layout.Controls.Add(Table(uses));
            layout.Controls.Add(Notes());
        }
        layout.Controls.Add(close);
        Controls.Add(layout);
    }

    private TableLayoutPanel Table(List<CommercialUse> uses)
    {
        var table = new TableLayoutPanel { AutoSize = true, ColumnCount = 5, Margin = Padding.Empty };
        AddRow(new Font(Font, FontStyle.Bold), "Last 7 days", "Time on", "Checks", "API price", "Share of a week");
        foreach (var use in uses)
        {
            AddRow(Font, CommercialAi.NameOf(use), use.Time, use.Checks.ToString("N0", CultureInfo.InvariantCulture), use.Price, use.Share);
        }
        return table;

        // Names on the left, numbers on the right.
        void AddRow(Font font, params string[] texts)
        {
            foreach (var text in texts)
            {
                var cell = Cell(text);
                cell.Font = font;
                cell.Anchor = text == texts[0] ? AnchorStyles.Left : AnchorStyles.Right;
                table.Controls.Add(cell);
            }
        }
    }

    private static Label Notes()
    {
        var notes = Cell(
            "API price: what the checks cost with an API key. A plan doesn't charge it.\n"
            + "Share of a week: an estimate for Claude Max 20x. On a smaller plan it's more.");
        notes.ForeColor = SystemColors.GrayText;
        return notes;
    }

    private static Label Cell(string text) => new() { Text = text, AutoSize = true, Margin = new Padding(6, 6, 18, 6) };
}
