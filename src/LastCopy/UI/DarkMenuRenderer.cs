using System.Drawing.Drawing2D;

namespace LastCopy.UI;

internal sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
{
    public static readonly Color MenuBack = Color.FromArgb(22, 27, 38);
    public static readonly Color MenuBorder = Color.FromArgb(43, 52, 71);
    public static readonly Color ItemHover = Color.FromArgb(36, 50, 77);
    public static readonly Color SeparatorColor = Color.FromArgb(39, 48, 66);
    public static readonly Color TextPrimary = Color.FromArgb(241, 245, 249);
    public static readonly Color TextMuted = Color.FromArgb(148, 163, 184);

    public DarkMenuRenderer() : base(new DarkColorTable())
    {
        RoundedEdges = false;
    }

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        using var brush = new SolidBrush(MenuBack);
        e.Graphics.FillRectangle(brush, e.AffectedBounds);
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        using var pen = new Pen(MenuBorder);
        Rectangle rect = new(0, 0, e.AffectedBounds.Width - 1, e.AffectedBounds.Height - 1);
        e.Graphics.DrawRectangle(pen, rect);
    }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        Rectangle rect = new(4, 2, e.Item.Width - 8, e.Item.Height - 4);
        if (e.Item.Selected && e.Item.Enabled)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var path = CreateRoundedRect(rect, 6);
            using var brush = new SolidBrush(ItemHover);
            e.Graphics.FillPath(brush, path);
        }
        else if (e.Item is ToolStripMenuItem { Checked: true } && e.Item.Enabled)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var path = CreateRoundedRect(rect, 6);
            using var brush = new SolidBrush(Color.FromArgb(28, 40, 62));
            e.Graphics.FillPath(brush, path);
        }
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? TextPrimary : TextMuted;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        int y = e.Item.Height / 2;
        using var pen = new Pen(SeparatorColor);
        e.Graphics.DrawLine(pen, 10, y, e.Item.Width - 10, y);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Rectangle box = new(e.ImageRectangle.Left + 2, e.ImageRectangle.Top + 2, 14, 14);
        using var fill = new SolidBrush(Color.FromArgb(56, 189, 248));
        using var path = CreateRoundedRect(box, 4);
        e.Graphics.FillPath(fill, path);

        using var pen = new Pen(Color.FromArgb(15, 23, 42), 2f);
        e.Graphics.DrawLines(pen, new Point[]
        {
            new Point(box.Left + 3, box.Top + 7),
            new Point(box.Left + 6, box.Top + 10),
            new Point(box.Left + 11, box.Top + 4)
        });
    }

    private static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
    {
        int d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(bounds.Left, bounds.Top, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Top, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private sealed class DarkColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => MenuBack;
        public override Color ImageMarginGradientBegin => MenuBack;
        public override Color ImageMarginGradientMiddle => MenuBack;
        public override Color ImageMarginGradientEnd => MenuBack;
        public override Color MenuBorder => DarkMenuRenderer.MenuBorder;
        public override Color MenuItemBorder => Color.Transparent;
        public override Color MenuItemSelected => ItemHover;
        public override Color SeparatorDark => SeparatorColor;
        public override Color SeparatorLight => SeparatorColor;
    }
}
