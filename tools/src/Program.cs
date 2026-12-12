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

    enum AudioScreen { Home, LoadingPreview, Preview, Saving, Success }

    sealed class AudioWindow : Form
    {
        private readonly Audio audio;
        private readonly AutoOpen autoOpen;
        private readonly Panel homeView = new Panel { Dock = DockStyle.Fill, AccessibleName = "home-view" };
        private readonly Panel previewView = new Panel { Dock = DockStyle.Fill, AccessibleName = "preview-view" };
        private readonly Panel activityView = new Panel { Dock = DockStyle.Fill, AccessibleName = "activity-view" };
        private readonly Panel successView = new Panel { Dock = DockStyle.Fill, AccessibleName = "success-view" };
        private readonly Label homeTitle = new Label { TextAlign = ContentAlignment.MiddleLeft };
        private readonly Label homeHint = new Label { TextAlign = ContentAlignment.MiddleLeft };
        private readonly Label linkLabel = new Label();
        private readonly TextBox link = new TextBox();
        private readonly Button paste = new Button();
        private readonly System.Windows.Forms.Timer previewDelay = new System.Windows.Forms.Timer { Interval = 500 };
        private readonly System.Windows.Forms.Timer successDelay = new System.Windows.Forms.Timer { Interval = 2000 };
        private readonly PictureBox thumbnail = new PictureBox { SizeMode = PictureBoxSizeMode.Zoom };
        private readonly Label title = new Label { AutoEllipsis = true };
        private readonly Label nameLabel = new Label();
        private readonly TextBox name = new TextBox { MaxLength = 104 };
        private readonly Button changeLink = new Button();
        private readonly Button save = new Button();
        private readonly Label activityMessage = new Label { TextAlign = ContentAlignment.MiddleCenter };
        private readonly Label activityHint = new Label { TextAlign = ContentAlignment.MiddleCenter };
        private readonly ProgressBar activityProgress = new ProgressBar
        {
            Style = ProgressBarStyle.Marquee, MarqueeAnimationSpeed = 30, Dock = DockStyle.Fill
        };
        private readonly Label successMark = new Label { Text = "\u2713", TextAlign = ContentAlignment.MiddleCenter };
        private readonly Label successMessage = new Label { TextAlign = ContentAlignment.MiddleCenter };
        private readonly Label returningHome = new Label { TextAlign = ContentAlignment.MiddleCenter };
        private readonly Label tracksLabel = new Label();
        private readonly ListBox tracks = new ListBox { HorizontalScrollbar = true, IntegralHeight = false };
        private readonly Label tracksStatus = new Label();
        private readonly Button language = new Button { AutoSize = true, Anchor = AnchorStyles.Left | AnchorStyles.Bottom };
        private readonly Button appUpdate = new Button();
        private readonly CheckBox autoOpenToggle = new CheckBox { AutoCheck = false, Anchor = AnchorStyles.Left };
        private readonly LinkLabel details = new LinkLabel { AutoSize = true, Visible = false };
        private readonly Label status = new Label();
        private readonly ToolStripMenuItem options = new ToolStripMenuItem();
        private readonly ToolStripMenuItem update = new ToolStripMenuItem();
        private Preview selected;
        private AudioScreen screen = AudioScreen.Home;
        private Phrase statusPhrase = Phrase.Ready;
        private object[] statusArgs = new object[0];
        private string errorDetail;
        private string successFileName;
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
            ClientSize = new Size(920, 590);
            MinimumSize = new Size(820, 550);
            AutoScaleMode = AutoScaleMode.Font;
            Font = new Font("Segoe UI", 10);
            StartPosition = FormStartPosition.CenterScreen;

            var menu = new MenuStrip();
            options.DropDownItems.Add(update);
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

            var editor = new TableLayoutPanel { ColumnCount = 1, RowCount = 3, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 16, 0) };
            editor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            editor.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            AddRow(editor, status, 56, DockStyle.Fill);
            AddRow(editor, details, 24, DockStyle.Top);
            status.Padding = new Padding(4, 6, 4, 0);

            var flowHost = new Panel { Dock = DockStyle.Fill };
            flowHost.Controls.Add(homeView);
            flowHost.Controls.Add(previewView);
            flowHost.Controls.Add(activityView);
            flowHost.Controls.Add(successView);
            editor.Controls.Add(flowHost, 0, 0);

            BuildHomeView();
            BuildPreviewView();
            BuildActivityView();
            BuildSuccessView();

            var library = new TableLayoutPanel { ColumnCount = 1, RowCount = 3, Dock = DockStyle.Fill, Margin = Padding.Empty };
            library.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            tracksLabel.Font = new Font(Font, FontStyle.Bold);
            AddRow(library, tracksLabel, 26, DockStyle.Fill);
            AddRow(library, tracks, 0, DockStyle.Fill);
            AddRow(library, tracksStatus, 30, DockStyle.Fill);

            language.Font = new Font("Segoe UI Symbol", 10);
            body.Controls.Add(editor, 0, 0);
            body.Controls.Add(library, 1, 0);
            var footer = ButtonRow(language, appUpdate, autoOpenToggle);
            footer.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
            footer.AutoSize = true;
            body.Controls.Add(footer, 0, 1);
            Controls.Add(body);
            Controls.Add(menu);

            language.Click += delegate { english = !english; UpdateText(); };
            appUpdate.Click += async delegate { await UpdateApp(); };
            autoOpenToggle.Click += async delegate { await ConfigureAutoOpen(); };
            link.TextChanged += delegate { QueuePreview(); };
            previewDelay.Tick += async delegate { await LoadPreview(); };
            successDelay.Tick += delegate
            {
                successDelay.Stop();
                link.Clear();
                ClearPreview();
                successFileName = null;
                SetStatus(Phrase.Ready);
                SetFlowView(AudioScreen.Home);
                RefreshControls();
            };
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
            changeLink.Click += delegate
            {
                SetStatus(Phrase.Ready);
                SetFlowView(AudioScreen.Home);
                link.Focus();
            };
            details.LinkClicked += delegate { MessageBox.Show(this, errorDetail, Text, MessageBoxButtons.OK, MessageBoxIcon.Information); };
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
            FormClosed += delegate { previewDelay.Dispose(); successDelay.Dispose(); ClearPreview(); };
            UpdateText();
            SetFlowView(AudioScreen.Home);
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
                var button = controls[i] as ButtonBase;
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

        private void BuildHomeView()
        {
            homeTitle.Font = new Font(Font.FontFamily, 18, FontStyle.Bold);
            homeHint.ForeColor = SystemColors.GrayText;
            homeHint.Padding = new Padding(0, 0, 0, 8);

            var layout = new TableLayoutPanel
            {
                ColumnCount = 1, RowCount = 6, Dock = DockStyle.Fill, Padding = new Padding(12, 4, 12, 4)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            AddRow(layout, homeTitle, 42, DockStyle.Fill);
            AddRow(layout, homeHint, 54, DockStyle.Fill);
            AddRow(layout, linkLabel, 27, DockStyle.Fill);
            AddRow(layout, ButtonRow(link, paste), 38, DockStyle.Fill);
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            homeView.Controls.Add(layout);
        }

        private void BuildPreviewView()
        {
            title.Font = new Font(Font, FontStyle.Bold);
            title.Padding = new Padding(2, 8, 2, 0);
            thumbnail.BorderStyle = BorderStyle.FixedSingle;
            thumbnail.BackColor = Color.FromArgb(245, 246, 248);
            save.BackColor = Color.FromArgb(36, 132, 72);
            save.ForeColor = Color.White;
            save.FlatStyle = FlatStyle.Flat;
            save.UseVisualStyleBackColor = false;

            var layout = new TableLayoutPanel
            {
                ColumnCount = 1, RowCount = 6, Dock = DockStyle.Fill, Padding = new Padding(12, 4, 12, 4)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 65));
            AddRow(layout, title, 42, DockStyle.Fill);
            AddRow(layout, nameLabel, 26, DockStyle.Fill);
            AddRow(layout, name, 32, DockStyle.Top);
            AddRow(layout, ButtonRow(changeLink, save), 42, DockStyle.Fill);
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 35));
            layout.Controls.Add(thumbnail, 0, 0);
            previewView.Controls.Add(layout);
        }

        private void BuildActivityView()
        {
            activityMessage.Font = new Font(Font.FontFamily, 16, FontStyle.Bold);
            activityHint.ForeColor = SystemColors.GrayText;
            var layout = new TableLayoutPanel
            {
                ColumnCount = 1, RowCount = 5, Dock = DockStyle.Fill, Padding = new Padding(28, 8, 28, 8)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 1));
            AddRow(layout, activityMessage, 42, DockStyle.Fill);
            AddRow(layout, activityHint, 48, DockStyle.Fill);
            AddRow(layout, activityProgress, 18, DockStyle.Fill);
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 1));
            activityView.Controls.Add(layout);
        }

        private void BuildSuccessView()
        {
            successView.BackColor = Color.FromArgb(232, 246, 236);
            successMark.Font = new Font(Font.FontFamily, 42, FontStyle.Bold);
            successMark.ForeColor = Color.FromArgb(31, 126, 67);
            successMark.BackColor = Color.Transparent;
            successMessage.Font = new Font(Font.FontFamily, 14, FontStyle.Bold);
            successMessage.ForeColor = Color.FromArgb(31, 106, 57);
            successMessage.BackColor = Color.Transparent;
            returningHome.ForeColor = Color.FromArgb(75, 105, 83);
            returningHome.BackColor = Color.Transparent;

            var layout = new TableLayoutPanel
            {
                ColumnCount = 1, RowCount = 5, Dock = DockStyle.Fill, Padding = new Padding(16)
            };
            layout.BackColor = successView.BackColor;
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 1));
            AddRow(layout, successMark, 68, DockStyle.Fill);
            AddRow(layout, successMessage, 64, DockStyle.Fill);
            AddRow(layout, returningHome, 32, DockStyle.Fill);
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 1));
            successView.Controls.Add(layout);
        }

        private void QueuePreview()
        {
            previewDelay.Stop();
            string id = Audio.VideoId(link.Text);
            if (selected != null && selected.id == id)
            {
                if (saved)
                    SetStatus(Phrase.Duplicate, name.Text + ".mp3");
                else
                    SetStatus(selected.Thumbnail == null ? Phrase.NoThumbnail : Phrase.ReadyToSave);
                SetFlowView(AudioScreen.Preview);
                RefreshControls();
                return;
            }

            if (selected != null)
                ClearPreview();
            if (id != null)
            {
                SetStatus(Phrase.LoadingPreview);
                SetFlowView(AudioScreen.LoadingPreview);
                previewDelay.Start();
            }
            else
            {
                SetFlowView(AudioScreen.Home);
                SetStatus(string.IsNullOrWhiteSpace(link.Text) ? Phrase.Ready : Phrase.InvalidLink);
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
            SetFlowView(AudioScreen.LoadingPreview);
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
                    SetFlowView(AudioScreen.Preview);
                }, isCurrent);
            }
            finally
            {
                previewing = false;
                if (!isCurrent() && !previewDelay.Enabled && Audio.VideoId(link.Text) != null)
                {
                    SetFlowView(AudioScreen.LoadingPreview);
                    previewDelay.Start();
                }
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

            Preview video = selected;
            SetFlowView(AudioScreen.Saving);
            await Work(Phrase.Saving, Phrase.SaveError, async delegate
            {
                if (File.Exists(Path.Combine(audio.Music, fileName)))
                {
                    SetFlowView(AudioScreen.Preview);
                    SetStatus(Phrase.NameTaken);
                    return;
                }
                string result = await Task.Run(() => audio.Save(video, fileName));
                saved = true;
                name.Text = Path.GetFileNameWithoutExtension(result);
                RefreshTracks(Path.GetFileName(result));
                SetStatus(Phrase.Saved, Path.GetFileName(result));
                successFileName = Path.GetFileName(result);
                successMessage.Text = Tr(Phrase.Saved, successFileName);
                SetFlowView(AudioScreen.Success);
                successDelay.Start();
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
            options.Enabled = appUpdate.Enabled = autoOpenToggle.Enabled = !busy && !previewing && !previewDelay.Enabled;
            autoOpenToggle.Checked = autoOpen.Enabled;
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
            homeTitle.Text = Tr(Phrase.HomeTitle);
            homeHint.Text = Tr(Phrase.HomeHint);
            linkLabel.Text = link.AccessibleName = Tr(Phrase.LinkLabel);
            paste.Text = Tr(Phrase.Paste);
            title.Text = selected == null ? Tr(Phrase.Preview) : selected.title;
            nameLabel.Text = name.AccessibleName = Tr(Phrase.NameLabel);
            save.Text = Tr(Phrase.Save);
            changeLink.Text = Tr(Phrase.ChangeLink);
            activityMessage.Text = Tr(screen == AudioScreen.Saving ? Phrase.Saving : Phrase.LoadingPreview);
            activityHint.Text = Tr(screen == AudioScreen.Saving ? Phrase.SavingHint : Phrase.LoadingHint);
            successMessage.Text = successFileName == null ? "" : Tr(Phrase.Saved, successFileName);
            returningHome.Text = Tr(Phrase.ReturningHome);
            tracksLabel.Text = tracks.AccessibleName = Tr(Phrase.Music);
            UpdateTracksStatus();
            language.Text = english ? "\U0001F310 BG" : "\U0001F310 EN";
            language.AccessibleName = Tr(Phrase.Language);
            appUpdate.Text = Tr(Phrase.AppUpdate);
            autoOpenToggle.Text = Tr(Phrase.AutoOpen);
            details.Text = Tr(Phrase.Details);
            status.Text = Tr(statusPhrase, statusArgs);
        }

        private void SetStatus(Phrase phrase, params object[] args)
        {
            statusPhrase = phrase;
            statusArgs = args;
            status.Text = Tr(phrase, args);
            status.ForeColor = IsError(phrase) ? Color.Firebrick :
                phrase == Phrase.Duplicate ? Color.DarkGoldenrod :
                phrase == Phrase.ReadyToSave ? Color.SeaGreen : SystemColors.ControlText;
            details.Visible = false;
            UpdateStatusLayout();
        }

        private void ShowError(Phrase phrase, Exception error)
        {
            SetStatus(phrase);
            errorDetail = error.Message;
            if (phrase == Phrase.PreviewError)
                SetFlowView(AudioScreen.Home);
            else if (phrase == Phrase.SaveError)
                SetFlowView(AudioScreen.Preview);
            details.Visible = true;
            UpdateStatusLayout();
        }

        private static bool IsError(Phrase phrase)
        {
            return phrase == Phrase.InvalidLink || phrase == Phrase.PreviewError || phrase == Phrase.SaveError ||
                phrase == Phrase.InvalidName || phrase == Phrase.NameTaken || phrase == Phrase.ClipboardError;
        }

        private void SetFlowView(AudioScreen next)
        {
            screen = next;
            homeView.Visible = next == AudioScreen.Home;
            previewView.Visible = next == AudioScreen.Preview;
            activityView.Visible = next == AudioScreen.LoadingPreview || next == AudioScreen.Saving;
            successView.Visible = next == AudioScreen.Success;
            status.Visible = next == AudioScreen.Home || next == AudioScreen.Preview;
            if (!status.Visible)
                details.Visible = false;
            UpdateStatusLayout();

            if (next == AudioScreen.LoadingPreview || next == AudioScreen.Saving)
            {
                activityMessage.Text = Tr(next == AudioScreen.LoadingPreview ? Phrase.LoadingPreview : Phrase.Saving);
                activityHint.Text = Tr(next == AudioScreen.LoadingPreview ? Phrase.LoadingHint : Phrase.SavingHint);
            }

            Control visibleView = next == AudioScreen.Home ? (Control)homeView :
                next == AudioScreen.Preview ? previewView :
                next == AudioScreen.Success ? successView : activityView;
            visibleView.BringToFront();
        }

        private void UpdateStatusLayout()
        {
            var layout = status.Parent as TableLayoutPanel;
            if (layout == null || layout.RowStyles.Count < 3)
                return;
            layout.RowStyles[1].Height = status.Visible ? 56 : 0;
            layout.RowStyles[2].Height = details.Visible ? 24 : 0;
        }
    }
}
