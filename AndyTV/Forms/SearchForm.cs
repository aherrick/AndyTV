using AndyTV.Data.Models;
using AndyTV.Data.Services;

namespace AndyTV;

// Type-to-filter picker over the already-loaded channel list; returns the chosen channel.
sealed class SearchForm : Form
{
    private const int MaxResults = 200;

    private readonly List<Channel> _channels;
    private readonly RecentSearchService _recentService;
    private readonly TextBox _search = new()
    {
        Anchor = AnchorStyles.Left | AnchorStyles.Right,
        PlaceholderText = "Search channels…",
    };

    // "Recent searches" with a Clear link, the recent search buttons and a divider; shown only while the box is empty.
    private readonly TableLayoutPanel _recent = new()
    {
        Dock = DockStyle.Top,
        AutoSize = true,
        ColumnCount = 2,
        Padding = new Padding(0, 10, 0, 0),
    };

    private readonly FlowLayoutPanel _recentTerms = new()
    {
        Dock = DockStyle.Fill,
        AutoSize = true,
        WrapContents = true,
        Margin = new Padding(0, 4, 0, 0),
    };

    private readonly ListBox _results = new()
    {
        Dock = DockStyle.Fill,
        IntegralHeight = false,
        BorderStyle = BorderStyle.None,
        BackColor = SystemColors.Control,
    };

    // Stands in for the results while there are none.
    private readonly Label _empty = new()
    {
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.MiddleCenter,
        ForeColor = SystemColors.GrayText,
    };

    public Channel Selected { get; private set; }

    public SearchForm(List<Channel> channels, RecentSearchService recentService)
    {
        _channels = channels;
        _recentService = recentService;

        Text = "Search Channels";
        Font = new Font("Segoe UI", 11f);
        Size = new Size(560, 600);
        Padding = new Padding(12);
        StartPosition = FormStartPosition.CenterParent;
        KeyPreview = true;

        _results.DisplayMember = nameof(Channel.DisplayName);
        _results.DoubleClick += (_, _) => Accept();
        _search.TextChanged += (_, _) => Filter();
        _search.KeyDown += OnSearchKeyDown;
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                Close();
            }
        };

        // Fill added before Top, and the last Top docks highest: search, then recent searches, then results.
        Controls.Add(_results);
        Controls.Add(_empty);
        Controls.Add(_recent);
        Controls.Add(BuildSearchRow());

        // The on-screen keyboard (for remote/touch use) opens with the window and whenever the box is tapped,
        // and goes away when a recent search fills the box or a channel is chosen.
        Shown += (_, _) => KeyboardHelper.ShowOnScreenKeyboard();
        _search.MouseDown += (_, _) => KeyboardHelper.ShowOnScreenKeyboard();
        FormClosed += (_, _) => KeyboardHelper.HideOnScreenKeyboard();

        BuildRecent();
        Filter();
        ActiveControl = _search;
    }

    private TableLayoutPanel BuildSearchRow()
    {
        var row = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2 };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.Controls.Add(
            new Label
            {
                Text = "", // Search glyph
                Font = new Font("Segoe MDL2 Assets", 12f),
                ForeColor = SystemColors.GrayText,
                AutoSize = true,
                Anchor = AnchorStyles.None,
                Margin = new Padding(0, 0, 6, 0),
            },
            0,
            0
        );
        row.Controls.Add(_search, 1, 0);
        return row;
    }

    private void BuildRecent()
    {
        var terms = _recentService.Get();
        foreach (var term in terms)
        {
            var button = new Button
            {
                Text = term,
                AutoSize = true,
                Padding = new Padding(6, 0, 6, 0),
                Margin = new Padding(0, 0, 8, 0),
            };
            button.Click += (_, _) => SearchFor(term);
            _recentTerms.Controls.Add(button);
        }

        var small = new Font(Font.FontFamily, 9f);
        var clear = new LinkLabel
        {
            Text = "Clear",
            Font = small,
            AutoSize = true,
            Anchor = AnchorStyles.Right,
            LinkBehavior = LinkBehavior.HoverUnderline,
            LinkColor = SystemColors.GrayText,
            ActiveLinkColor = SystemColors.ControlText,
        };
        clear.LinkClicked += (_, _) => ClearRecent();
        var divider = new Label
        {
            Height = 1,
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(50, SystemColors.ControlText),
            Margin = new Padding(0, 10, 0, 6),
        };

        _recent.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _recent.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _recent.Controls.Add(
            new Label
            {
                Text = "Recent searches",
                Font = small,
                ForeColor = SystemColors.GrayText,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
            },
            0,
            0
        );
        _recent.Controls.Add(clear, 1, 0);
        _recent.Controls.Add(_recentTerms, 0, 1);
        _recent.SetColumnSpan(_recentTerms, 2);
        _recent.Controls.Add(divider, 0, 2);
        _recent.SetColumnSpan(divider, 2);
    }

    // Accept saves the term and moves it to the front, so a click alone changes nothing. The keyboard
    // goes away so the results show; focus returns to the box so Enter plays the top match.
    private void SearchFor(string term)
    {
        KeyboardHelper.HideOnScreenKeyboard();
        _search.Text = term;
        _search.Focus();
        _search.SelectionStart = term.Length;
    }

    private void ClearRecent()
    {
        _recentService.Clear();
        foreach (var button in _recentTerms.Controls.OfType<Button>().ToList())
        {
            button.Dispose();
        }
        _recent.Hide();
        _search.Focus();
    }

    private void Filter()
    {
        var term = _search.Text.Trim();
        _recent.Visible = term.Length == 0 && _recentTerms.HasChildren;

        List<Channel> matches =
            term.Length == 0
                ? []
                : [.. _channels.Where(c => c.DisplayName.Contains(term, StringComparison.OrdinalIgnoreCase)).Take(MaxResults)];
        // Never assign null: that clears DisplayMember. DataSource resets selection to the first (top) match, so Enter plays it.
        _results.DataSource = matches;
        _results.Visible = matches.Count > 0;
        _empty.Visible = matches.Count == 0;
        _empty.Text = term.Length == 0 ? "Search for a channel to get started" : $"No channels match “{term}”";
    }

    private void OnSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter)
        {
            Accept();
            e.Handled = true;
        }
        else if (e.KeyCode == Keys.Down && _results.Items.Count > 0)
        {
            _results.Focus();
            e.Handled = true;
        }
    }

    private void Accept()
    {
        if (_results.SelectedItem is Channel channel)
        {
            Selected = channel;
            // Only a search that led to a channel is kept, so partial terms like "f", "fo" never fill the history.
            _recentService.Add(_search.Text.Trim());
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
