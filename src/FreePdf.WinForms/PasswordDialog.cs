using System.Drawing;
using System.Windows.Forms;

namespace FreePdf.WinForms
{
    /// <summary>The small window <see cref="PdfViewer"/> shows to ask for the password of an encrypted PDF.</summary>
    internal sealed class PasswordDialog : Form
    {
        private readonly TextBox _password;

        private PasswordDialog(string? fileName, bool retry)
        {
            Text = "Password required";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = MaximizeBox = ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.Font;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(12);

            var layout = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, Dock = DockStyle.Fill };
            var message = (fileName == null ? "This document" : $"“{fileName}”") + " is protected. Enter its password to open it.";
            layout.Controls.Add(new Label { Text = message, AutoSize = true, MaximumSize = new Size(360, 0), Margin = new Padding(0, 0, 0, 8) });
            if (retry)
            {
                layout.Controls.Add(new Label { Text = "That password is not right. Try again.", AutoSize = true, ForeColor = Color.DarkRed, Margin = new Padding(0, 0, 0, 8) });
            }

            _password = new TextBox { UseSystemPasswordChar = true, Width = 360 };
            layout.Controls.Add(_password);

            var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 12, 0, 0) };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
            var ok = new Button { Text = "Open", DialogResult = DialogResult.OK, AutoSize = true };
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(ok);
            layout.Controls.Add(buttons);
            Controls.Add(layout);
            AcceptButton = ok;
            CancelButton = cancel;
        }

        /// <summary>Shows the dialog; the password, or null if cancelled.</summary>
        public static string? Ask(IWin32Window? owner, string? fileName, bool retry)
        {
            using var dialog = new PasswordDialog(fileName, retry);
            return dialog.ShowDialog(owner) == DialogResult.OK ? dialog._password.Text : null;
        }
    }
}
