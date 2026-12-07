using System.ComponentModel;
using System.Diagnostics;

namespace EmojiWilds.WinForms.Game;

/// <summary>
/// The window of the game. The app draws its screens in the columns and rows of a terminal, and the window gives the
/// cells a size that fills it (<see cref="CellLayout"/>). The window pauses the game when it loses the focus.
/// F11 or Alt+Enter switches the full screen.
/// </summary>
[DesignerCategory("Code")]
internal sealed class EmojiWildsForm : Form
{
    private readonly App app;
    private readonly ScreenPainter painter = new();
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 10 };
    private readonly Stopwatch clock = new();
    private CellLayout layout;
    private Screen? screen;
    private long nextTick;
    private bool fullScreen;
    private bool fullScreenKeyIsDown;
    private FormWindowState windowedState;

    public EmojiWildsForm(App app)
    {
        ArgumentNullException.ThrowIfNull(app);

        this.app = app;
        DoubleBuffered = true;
        ResizeRedraw = true;
        Text = "Emoji Wilds";
        BackColor = Color.FromArgb(unchecked((int)0xFF000000) | Palette.Background);
        StartPosition = FormStartPosition.CenterScreen;
        var area = System.Windows.Forms.Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 800);
        ClientSize = new Size(area.Width * 3 / 4, area.Height * 3 / 4);
        MinimumSize = new Size(400, 300);
        layout = CellLayout.For(ClientSize);
        timer.Tick += (_, _) => Advance();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        layout = CellLayout.For(ClientSize);
        clock.Start();
        Advance();
        timer.Start();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        layout = CellLayout.For(ClientSize);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // The painter covers the whole window.
        if (screen == null)
        {
            base.OnPaintBackground(e);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (screen == null || ClientSize.Width <= 0 || ClientSize.Height <= 0)
        {
            return;
        }

        var deviceContext = e.Graphics.GetHdc();
        try
        {
            painter.Paint(deviceContext, ClientRectangle, screen, layout);
        }
        finally
        {
            e.Graphics.ReleaseHdc(deviceContext);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        e.Handled = true;
        if (e.KeyCode == Keys.F11 || (e.Alt && e.KeyCode == Keys.Enter))
        {
            // A held key raises KeyDown again and again: the window switches once for every press.
            if (!fullScreenKeyIsDown)
            {
                fullScreenKeyIsDown = true;
                SetFullScreen(!fullScreen);
            }

            // No beep for Alt+Enter.
            e.SuppressKeyPress = true;
            return;
        }

        // The keys of the game have the same codes in both enumerations: letters, arrows, Enter, Space, Escape and F1.
        app.HandleKey(new ConsoleKeyInfo('\0', (ConsoleKey)(int)e.KeyCode, e.Shift, e.Alt, e.Control));
        if (!app.IsRunning)
        {
            Close();
        }
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (e.KeyCode is Keys.F11 or Keys.Enter)
        {
            fullScreenKeyIsDown = false;
        }
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        fullScreenKeyIsDown = false;
        app.Pause();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (!e.Cancel)
        {
            timer.Stop();
            app.Quit();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();
            painter.Dispose();
        }

        base.Dispose(disposing);
    }

    /// <summary>
    /// Plays the game moments that are due and shows the last screen.
    /// </summary>
    private void Advance()
    {
        var now = clock.ElapsedMilliseconds;
        if (now < nextTick)
        {
            return;
        }

        if (now - nextTick > 500)
        {
            // The window was stopped (for example while it was moved): no hurry to catch up.
            nextTick = now;
        }

        while (now >= nextTick && app.IsRunning)
        {
            screen = app.Tick(layout.Columns, layout.Rows);
            nextTick += App.TickMilliseconds;
        }

        Invalidate();
        if (!app.IsRunning)
        {
            Close();
        }
    }

    private void SetFullScreen(bool value)
    {
        fullScreen = value;
        if (value)
        {
            windowedState = WindowState;

            // A maximized window keeps the taskbar visible after its border is removed, unless it is maximized again.
            WindowState = FormWindowState.Normal;
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Maximized;
            Cursor.Hide();
        }
        else
        {
            Cursor.Show();
            FormBorderStyle = FormBorderStyle.Sizable;
            WindowState = windowedState;
        }
    }
}
