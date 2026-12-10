namespace ZeroPad.Server.Controls;

internal enum LogLevel { Info, Warning }

/// <summary>Read-only activity list: dim time stamps, warnings in amber, oldest lines dropped after a few hundred.</summary>
internal sealed class LogView : RichTextBox
{
    private const int MaxLines = 300;
    private int _lines;

    public LogView()
    {
        ReadOnly = true;
        BorderStyle = BorderStyle.None;
        BackColor = Theme.Surface;
        ForeColor = Theme.Text;
        Font = Theme.Mono(9f);
        ScrollBars = RichTextBoxScrollBars.Vertical;
        DetectUrls = false;
        WordWrap = true;
        TabStop = false;
        HideSelection = true;
        Cursor = Cursors.Default;
    }

    public void Add(string text, LogLevel level)
    {
        if (_lines >= MaxLines)
        {
            var cut = GetFirstCharIndexFromLine(MaxLines / 3);
            if (cut > 0)
            {
                Select(0, cut);
                SelectedText = "";
                _lines -= MaxLines / 3;
            }
        }

        SelectionStart = TextLength;
        SelectionLength = 0;
        SelectionColor = Theme.TextFaint;
        AppendText(DateTime.Now.ToString("HH:mm:ss") + "  ");
        SelectionColor = level == LogLevel.Warning ? Theme.Caution : Theme.Text;
        AppendText(text + "\n");
        _lines++;
        SelectionStart = TextLength;
        ScrollToCaret();
    }
}
