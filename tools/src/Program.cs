using System;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace UsbAudio
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            int parent;
            if (args.Length == 5 && args[0] == "--apply-update" && int.TryParse(args[1], out parent))
            {
                bool english = args[4] == "en";
                try { AppUpdate.Apply(parent, args[2], args[3], english); }
                catch (IOException error) { UpdateError(error, english); }
                catch (UnauthorizedAccessException error) { UpdateError(error, english); }
                catch (Win32Exception error) { UpdateError(error, english); }
                return;
            }

            if (args.Length == 1 && args[0] == "--watch")
            {
                try { new AutoOpen().Watch(); }
                catch (IOException error) { WatchError(error); }
                catch (UnauthorizedAccessException error) { WatchError(error); }
                catch (Win32Exception error) { WatchError(error); }
                return;
            }

            bool owns;
            using (var mutex = new Mutex(true, @"Local\UsbAudioWindow", out owns))
            {
                if (!owns)
                    return;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new AudioWindow(new Audio(AppDomain.CurrentDomain.BaseDirectory), new AutoOpen(),
                    args.Length == 1 && args[0] == "--english"));
            }
        }

        private static void WatchError(Exception error)
        {
            MessageBox.Show(UiText.Get(Phrase.WatchError, false) + "\r\n\r\n" +
                error.Message, UiText.Get(Phrase.AppTitle, false), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private static void UpdateError(Exception error, bool english)
        {
            MessageBox.Show(UiText.Get(Phrase.AppUpdateError, english) + "\r\n\r\n" + error.Message,
                UiText.Get(Phrase.AppTitle, english), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    sealed class AudioWindow : Form
    {
        private readonly Audio audio;
        private readonly AutoOpen autoOpen;
        private readonly Label linkLabel = new Label();
        private readonly TextBox link = new TextBox();
        private readonly Button paste = new Button();
        private readonly System.Windows.Forms.Timer previewDelay = new System.Windows.Forms.Timer { Interval = 500 };
        private readonly PictureBox thumbnail = new PictureBox { SizeMode = PictureBoxSizeMode.Zoom };
        private readonly Label title = new Label { AutoEllipsis = true };
        private readonly Label nameLabel = new Label();
        private readonly TextBox name = new TextBox { MaxLength = 104 };
        private readonly Button save = new Button();
        private readonly Label tracksLabel = new Label();
        private readonly ListBox tracks = new ListBox { HorizontalScrollbar = true, IntegralHeight = false };
        private readonly Label tracksStatus = new Label();
        private readonly Button language = new Button { AutoSize = true, Anchor = AnchorStyles.Left | AnchorStyles.Bottom };
        private readonly Button appUpdate = new Button();
        private readonly LinkLabel details = new LinkLabel { AutoSize = true, Visible = false };
        private readonly Label status = new Label();
        private readonly ToolStripMenuItem options = new ToolStripMenuItem();
        private readonly ToolStripMenuItem setup = new ToolStripMenuItem();
        private readonly ToolStripMenuItem update = new ToolStripMenuItem();
        private Preview selected;
        private Phrase statusPhrase = Phrase.Ready;
        private object[] statusArgs = new object[0];
        private string errorDetail;
        private bool english;
        private bool busy;
        private bool previewing;
        private bool saved;
        private bool tracksError;

        public AudioWindow(Audio audio, AutoOpen autoOpen, bool english = false)
        {
            this.audio = audio;
            this.autoOpen = autoOpen;
            this.english = english;
            ClientSize = new Size(860, 545);
            MinimumSize = new Size(770, 525);
            AutoScaleMode = AutoScaleMode.Font;
            Font = new Font("Segoe UI", 10);
            StartPosition = FormStartPosition.CenterScreen;

            var menu = new MenuStrip();
            options.DropDownItems.Add(setup);
            options.DropDownItems.Add(update);
            options.DropDownOpening += delegate { UpdateSetupText(); };
            menu.Items.Add(options);
            MainMenuStrip = menu;

            var body = new TableLayoutPanel
            {
                ColumnCount = 2,
                RowCount = 2,
                Dock = DockStyle.Fill,
                Padding = new Padding(18, 12, 18, 12)
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            body.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var editor = new TableLayoutPanel { ColumnCount = 1, RowCount = 9, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 16, 0) };
            editor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            AddRow(editor, linkLabel, 26, DockStyle.Fill);
            AddRow(editor, ButtonRow(link, paste), 36, DockStyle.Fill);
            AddRow(editor, thumbnail, 0, DockStyle.Fill);
            AddRow(editor, title, 30, DockStyle.Fill);
            title.Font = new Font(Font, FontStyle.Bold);
            AddRow(editor, nameLabel, 25, DockStyle.Fill);
            AddRow(editor, name, 32, DockStyle.Top);
            AddRow(editor, ButtonRow(save), 38, DockStyle.Fill);
            AddRow(editor, status, 64, DockStyle.Fill);
            AddRow(editor, details, 24, DockStyle.Top);

            var library = new TableLayoutPanel { ColumnCount = 1, RowCount = 3, Dock = DockStyle.Fill, Margin = Padding.Empty };
            library.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            tracksLabel.Font = new Font(Font, FontStyle.Bold);
            AddRow(library, tracksLabel, 26, DockStyle.Fill);
            AddRow(library, tracks, 0, DockStyle.Fill);
            AddRow(library, tracksStatus, 30, DockStyle.Fill);

            language.Font = new Font("Segoe UI Symbol", 10);
            body.Controls.Add(editor, 0, 0);
            body.Controls.Add(library, 1, 0);
            var footer = ButtonRow(language, appUpdate);
            footer.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
            footer.AutoSize = true;
            body.Controls.Add(footer, 0, 1);
            Controls.Add(body);
            Controls.Add(menu);

            language.Click += delegate { english = !english; UpdateText(); };
            appUpdate.Click += async delegate { await UpdateApp(); };
            link.TextChanged += delegate { QueuePreview(); };
            previewDelay.Tick += async delegate { await LoadPreview(); };
            paste.Click += delegate
            {
                try
                {
                    if (!Clipboard.ContainsText())
                    {
                        SetStatus(Phrase.EmptyClipboard);
                        return;
                    }
                    string clipboard = Clipboard.GetText().Trim();
                    if (clipboard == link.Text)
                        QueuePreview();
                    else
                        link.Text = clipboard;
                }
                catch (ExternalException error)
                {
                    ShowError(Phrase.ClipboardError, error);
                }
            };
            save.Click += async delegate { await SaveAudio(); };
            details.LinkClicked += delegate { MessageBox.Show(this, errorDetail, Text, MessageBoxButtons.OK, MessageBoxIcon.Information); };
            setup.Click += async delegate { await ConfigureAutoOpen(); };
            update.Click += async delegate
            {
                await Work(Phrase.Updating, Phrase.UpdateError, async delegate
                {
                    await Task.Run((Action)audio.Update);
                    SetStatus(Phrase.Updated);
                });
            };
            Activated += delegate { RefreshTracks(); };
            FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                if (busy || previewing)
                {
                    e.Cancel = true;
                    MessageBox.Show(this, Tr(Phrase.WaitToClose), Text);
                }
            };
            FormClosed += delegate { previewDelay.Dispose(); ClearPreview(); };
            UpdateText();
            RefreshControls();
        }

        private static void AddRow(TableLayoutPanel panel, Control control, int height, DockStyle dock)
        {
            int row = panel.RowStyles.Count;
            panel.RowStyles.Add(height == 0 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.Absolute, height));
            control.Dock = dock;
            panel.Controls.Add(control, 0, row);
        }

        private static TableLayoutPanel ButtonRow(params Control[] controls)
        {
            var row = new TableLayoutPanel { ColumnCount = controls.Length, RowCount = 1, Margin = Padding.Empty };
            for (int i = 0; i < controls.Length; i++)
            {
                var button = controls[i] as Button;
                if (button != null)
                {
                    row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                    button.AutoSize = true;
                    button.Padding = new Padding(8, 0, 8, 0);
                }
                else
                {
                    row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                    controls[i].Dock = DockStyle.Fill;
                }
                row.Controls.Add(controls[i], i, 0);
            }
            return row;
        }

        private void QueuePreview()
        {
            previewDelay.Stop();
            string id = Audio.VideoId(link.Text);
            if (selected == null || selected.id != id)
            {
                ClearPreview();
                SetStatus(id != null ? Phrase.LoadingPreview :
                    string.IsNullOrWhiteSpace(link.Text) ? Phrase.Ready : Phrase.InvalidLink);
                if (id != null)
                    previewDelay.Start();
            }
            RefreshControls();
        }

        private async Task LoadPreview()
        {
            previewDelay.Stop();
            string id = Audio.VideoId(link.Text);
            if (busy || previewing || id == null || (selected != null && selected.id == id))
                return;

            previewing = true;
            RefreshControls();
            Func<bool> isCurrent = () => Audio.VideoId(link.Text) == id;
            try
            {
                await RunOperation(Phrase.PreviewError, async delegate
                {
                    string existing = null;
                    var fetched = await Task.Run(delegate
                    {
                        existing = audio.FindSaved(id);
                        return audio.GetPreview(id);
                    });
                    if (!isCurrent())
                    {
                        if (fetched.Thumbnail != null)
                            fetched.Thumbnail.Dispose();
                        return;
                    }

                    selected = fetched;
                    title.Text = selected.title;
                    thumbnail.Image = selected.Thumbnail;
                    saved = existing != null;
                    name.Text = saved ? Path.GetFileNameWithoutExtension(existing) : Audio.DefaultName(selected);
                    if (saved)
                    {
                        RefreshTracks(Path.GetFileName(existing));
                        SetStatus(Phrase.Duplicate, Path.GetFileName(existing));
                    }
                    else
                        SetStatus(selected.Thumbnail == null ? Phrase.NoThumbnail : Phrase.ReadyToSave);
                }, isCurrent);
            }
            finally
            {
                previewing = false;
                if (!isCurrent() && !previewDelay.Enabled && Audio.VideoId(link.Text) != null)
                    previewDelay.Start();
                RefreshControls();
            }
        }

        private async Task SaveAudio()
        {
            string fileName = Audio.FileName(name.Text);
            if (fileName == null)
            {
                SetStatus(Phrase.InvalidName);
                name.Focus();
                return;
            }

            string id = selected.id;
            await Work(Phrase.Saving, Phrase.SaveError, async delegate
            {
                if (File.Exists(Path.Combine(audio.Music, fileName)))
                {
                    SetStatus(Phrase.NameTaken);
                    return;
                }
                string result = await Task.Run(() => audio.Save(id, fileName));
                saved = true;
                name.Text = Path.GetFileNameWithoutExtension(result);
                RefreshTracks(Path.GetFileName(result));
                SetStatus(Phrase.Saved, Path.GetFileName(result));
            });
        }

        private async Task ConfigureAutoOpen()
        {
            bool disable = autoOpen.Enabled;
            if (!Confirm(disable ? Phrase.ConfirmAutoOff : Phrase.ConfirmAutoOn))
                return;

            await Work(Phrase.AutoChanging, Phrase.AutoError, async delegate
            {
                await Task.Run(delegate
                {
                    if (disable)
                        autoOpen.Disable();
                    else
                    {
                        autoOpen.Enable(Application.ExecutablePath);
                        autoOpen.Start();
                    }
                });
                SetStatus(disable ? Phrase.AutoDisabled : Phrase.AutoEnabled);
            });
        }

        private async Task UpdateApp()
        {
            bool pendingInstall = false;
            Phrase previousStatus = statusPhrase;
            object[] previousArgs = statusArgs;
            await Work(Phrase.AppUpdateChecking, Phrase.AppUpdateError, async delegate
            {
                var release = await Task.Run((Func<AppUpdate>)AppUpdate.Check);
                if (release == null)
                {
                    SetStatus(Phrase.AppUpToDate, AppUpdate.CurrentVersion);
                    return;
                }
                if (!Confirm(Phrase.ConfirmAppUpdate, release.Version))
                {
                    SetStatus(previousStatus, previousArgs);
                    return;
                }
                SetStatus(Phrase.AppUpdateDownloading, release.Version);
                bool useEnglish = english;
                await Task.Run(() => release.StageAndStart(Application.ExecutablePath, useEnglish));
                pendingInstall = true;
            });
            if (pendingInstall)
                Close();
        }

        private bool Confirm(Phrase question, params object[] args)
        {
            using (var dialog = new Form
            {
                Text = Text, Font = Font, ClientSize = new Size(420, 210), FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false, MinimizeBox = false, MaximizeBox = false
            })
            {
                var yes = new Button { Text = Tr(Phrase.Yes), DialogResult = DialogResult.Yes, AutoSize = true };
                var no = new Button { Text = Tr(Phrase.No), DialogResult = DialogResult.No, AutoSize = true };
                var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 36 };
                buttons.Controls.Add(no);
                buttons.Controls.Add(yes);
                dialog.Controls.Add(new Label { Text = Tr(question, args), Dock = DockStyle.Fill, Padding = new Padding(12) });
                dialog.Controls.Add(buttons);
                dialog.AcceptButton = no;
                dialog.CancelButton = no;
                return dialog.ShowDialog(this) == DialogResult.Yes;
            }
        }

        private async Task Work(Phrase progress, Phrase failure, Func<Task> work)
        {
            busy = true;
            RefreshControls();
            SetStatus(progress);
            try { await RunOperation(failure, work, () => true); }
            finally { busy = false; RefreshControls(); }
        }

        private async Task RunOperation(Phrase failure, Func<Task> work, Func<bool> isCurrent)
        {
            try { await work(); }
            catch (IOException error) { if (isCurrent()) ShowError(failure, error); }
            catch (UnauthorizedAccessException error) { if (isCurrent()) ShowError(failure, error); }
            catch (ExternalException error) { if (isCurrent()) ShowError(failure, error); }
            catch (ArgumentException error) { if (isCurrent()) ShowError(failure, error); }
            catch (InvalidOperationException error) { if (isCurrent()) ShowError(failure, error); }
        }

        private void ClearPreview()
        {
            thumbnail.Image = null;
            if (selected != null && selected.Thumbnail != null)
                selected.Thumbnail.Dispose();
            selected = null;
            saved = false;
            title.Text = Tr(Phrase.Preview);
            name.Clear();
        }

        private void RefreshControls()
        {
            link.Enabled = paste.Enabled = !busy;
            options.Enabled = appUpdate.Enabled = !busy && !previewing && !previewDelay.Enabled;
            name.Enabled = save.Enabled = !busy && !previewing && selected != null && !saved;
            AcceptButton = save.Enabled ? save : null;
        }

        private void RefreshTracks(string selection = null)
        {
            selection = selection ?? tracks.SelectedItem as string;
            tracks.BeginUpdate();
            try
            {
                tracks.Items.Clear();
                tracks.Items.AddRange(audio.SavedTracks());
                if (selection != null)
                    tracks.SelectedItem = selection;
                tracksError = false;
            }
            catch (IOException) { tracksError = true; }
            catch (UnauthorizedAccessException) { tracksError = true; }
            finally { tracks.EndUpdate(); }
            UpdateTracksStatus();
        }

        private void UpdateTracksStatus()
        {
            tracksStatus.Text = tracksError ? Tr(Phrase.MusicError) : tracks.Items.Count == 0 ? Tr(Phrase.EmptyMusic) : "";
        }

        private string Tr(Phrase phrase, params object[] args)
        {
            return UiText.Get(phrase, english, args);
        }

        private void UpdateText()
        {
            Text = Tr(Phrase.AppTitle);
            options.Text = Tr(Phrase.Options);
            update.Text = Tr(Phrase.Update);
            UpdateSetupText();
            linkLabel.Text = link.AccessibleName = Tr(Phrase.LinkLabel);
            paste.Text = Tr(Phrase.Paste);
            title.Text = selected == null ? Tr(Phrase.Preview) : selected.title;
            nameLabel.Text = name.AccessibleName = Tr(Phrase.NameLabel);
            save.Text = Tr(Phrase.Save);
            tracksLabel.Text = tracks.AccessibleName = Tr(Phrase.Music);
            UpdateTracksStatus();
            language.Text = english ? "\U0001F310 BG" : "\U0001F310 EN";
            language.AccessibleName = Tr(Phrase.Language);
            appUpdate.Text = Tr(Phrase.AppUpdate);
            details.Text = Tr(Phrase.Details);
            status.Text = Tr(statusPhrase, statusArgs);
        }

        private void UpdateSetupText()
        {
            setup.Text = Tr(autoOpen.Enabled ? Phrase.AutoOff : Phrase.AutoOn);
        }

        private void SetStatus(Phrase phrase, params object[] args)
        {
            statusPhrase = phrase;
            statusArgs = args;
            status.Text = Tr(phrase, args);
            details.Visible = false;
        }

        private void ShowError(Phrase phrase, Exception error)
        {
            SetStatus(phrase);
            errorDetail = error.Message;
            details.Visible = true;
        }
    }
}
