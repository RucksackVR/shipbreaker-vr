using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ShipbreakerVR.Launcher
{
    // The launcher's window, built in code: game folder, mod version (install, update, switch, remove), own posters,
    // and a log at the bottom.
    internal sealed class MainForm : Form
    {
        private readonly Settings settings = Settings.Load();
        private readonly LauncherConfig config;
        private readonly string[] args;
        private readonly string logFile = Path.Combine(LauncherConfig.DataFolder, "launcher.log");

        private string game;
        private List<ReleaseFile> modFiles = new List<ReleaseFile>();
        private ReleaseFile launcherUpdate;
        private InstallStatus status;
        private bool busy;

        // Controls
        private readonly Panel updateBanner = new Panel();
        private readonly Label updateLabel = new Label();
        private readonly Button updateButton = new Button();

        private readonly Label gameLabel = new Label();
        private readonly Button findGameButton = new Button();
        private readonly Button chooseGameButton = new Button();
        private readonly Button startGameButton = new Button();

        private readonly Label installedLabel = new Label();
        private readonly Label warningLabel = new Label();
        private readonly ComboBox versionBox = new ComboBox();
        private readonly CheckBox prereleaseBox = new CheckBox();
        private readonly LinkLabel notesLink = new LinkLabel();
        private readonly Button installButton = new Button();
        private readonly Button uninstallButton = new Button();
        private readonly Button zipButton = new Button();
        private readonly Button reloadButton = new Button();

        private readonly Label posterLabel = new Label();
        private readonly Button posterOpenButton = new Button();
        private readonly Button posterChooseButton = new Button();
        private readonly Button posterShortcutButton = new Button();
        private readonly Button posterResetButton = new Button();

        private readonly ProgressBar progress = new ProgressBar();
        private readonly TextBox logBox = new TextBox();

        public MainForm(string[] args)
        {
            this.args = args;
            config = new LauncherConfig(settings);
            BuildLayout();
        }

        // --- Layout ---

        private void BuildLayout()
        {
            Text = $"ShipbreakerVR Launcher {SelfUpdater.Current}";
            Font = new Font("Segoe UI", 9f);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(760, 640);
            MinimumSize = new Size(640, 560);
            StartPosition = FormStartPosition.CenterScreen;

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(10), AutoSize = false };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Controls.Add(root);

            // Launcher update
            updateBanner.BackColor = Color.FromArgb(255, 244, 200);
            updateBanner.Padding = new Padding(8);
            updateBanner.Dock = DockStyle.Fill;
            updateBanner.AutoSize = true;
            updateBanner.Visible = false;
            var bannerRow = Row();
            updateLabel.AutoSize = true;
            updateLabel.Margin = new Padding(3, 8, 12, 3);
            Setup(updateButton, Loc.T("Launcher aktualisieren", "Update launcher"), (s, e) => UpdateLauncher());
            bannerRow.Controls.AddRange(new Control[] { updateLabel, updateButton });
            updateBanner.Controls.Add(bannerRow);
            root.Controls.Add(updateBanner);

            // Game
            var gameBox = Group(Loc.T("Spiel", "Game"));
            var gameTable = Stack();
            gameLabel.AutoSize = true;
            gameLabel.MaximumSize = new Size(700, 0);
            gameTable.Controls.Add(gameLabel);
            var gameRow = Row();
            Setup(findGameButton, Loc.T("Automatisch suchen", "Find automatically"), (s, e) => FindGame(true));
            Setup(chooseGameButton, Loc.T("Ordner wählen …", "Choose folder …"), (s, e) => ChooseGame());
            Setup(startGameButton, Loc.T("Spiel starten", "Start game"), (s, e) => StartGame());
            gameRow.Controls.AddRange(new Control[] { findGameButton, chooseGameButton, startGameButton });
            gameTable.Controls.Add(gameRow);
            gameBox.Controls.Add(gameTable);
            root.Controls.Add(gameBox);

            // Mod
            var modBox = Group("ShipbreakerVR");
            var modTable = Stack();
            installedLabel.AutoSize = true;
            installedLabel.Font = new Font(Font, FontStyle.Bold);
            warningLabel.AutoSize = true;
            warningLabel.MaximumSize = new Size(700, 0);
            warningLabel.ForeColor = Color.FromArgb(170, 60, 0);
            warningLabel.Visible = false;
            modTable.Controls.Add(installedLabel);
            modTable.Controls.Add(warningLabel);
            var versionRow = Row();
            var versionLabel = new Label { Text = Loc.T("Version:", "Version:"), AutoSize = true, Margin = new Padding(3, 7, 3, 3) };
            versionBox.DropDownStyle = ComboBoxStyle.DropDownList;
            versionBox.Width = 230;
            versionBox.Margin = new Padding(3, 4, 8, 3);
            versionBox.SelectedIndexChanged += (s, e) => UpdateButtons();
            prereleaseBox.Text = Loc.T("Testversionen zeigen", "Show test versions");
            prereleaseBox.AutoSize = true;
            prereleaseBox.Margin = new Padding(3, 6, 8, 3);
            prereleaseBox.Checked = settings.GetBool("ShowPrereleases");
            prereleaseBox.CheckedChanged += (s, e) => { settings.Set("ShowPrereleases", prereleaseBox.Checked ? "true" : null); FillVersions(); };
            notesLink.Text = Loc.T("Versionshinweise", "Release notes");
            notesLink.AutoSize = true;
            notesLink.Margin = new Padding(3, 7, 3, 3);
            notesLink.LinkClicked += (s, e) => { if (SelectedFile != null) OpenUrl(SelectedFile.Release.Page); };
            versionRow.Controls.AddRange(new Control[] { versionLabel, versionBox, prereleaseBox, notesLink });
            modTable.Controls.Add(versionRow);
            var modRow = Row();
            Setup(installButton, Loc.T("Installieren", "Install"), (s, e) => InstallSelected());
            installButton.Font = new Font(Font, FontStyle.Bold);
            Setup(uninstallButton, Loc.T("Deinstallieren …", "Uninstall …"), (s, e) => Uninstall());
            Setup(zipButton, Loc.T("ZIP-Datei installieren …", "Install ZIP file …"), (s, e) => InstallZip());
            Setup(reloadButton, Loc.T("Neu laden", "Reload"), (s, e) => { RefreshStatus(); FetchReleases(); });
            modRow.Controls.AddRange(new Control[] { installButton, uninstallButton, zipButton, reloadButton });
            modTable.Controls.Add(modRow);
            modTable.Controls.Add(new Label
            {
                Text = Loc.T("Einstellungen, eigene Poster und Spielstände bleiben beim Aktualisieren und Deinstallieren erhalten.",
                    "Settings, own posters and save games are kept when updating or uninstalling."),
                AutoSize = true, MaximumSize = new Size(700, 0), ForeColor = SystemColors.GrayText,
            });
            modBox.Controls.Add(modTable);
            root.Controls.Add(modBox);

            // Posters
            var posterBox = Group(Loc.T("Eigene Poster in der Station", "Own posters in the station"));
            var posterTable = Stack();
            posterLabel.AutoSize = true;
            posterLabel.MaximumSize = new Size(700, 0);
            posterTable.Controls.Add(posterLabel);
            var posterRow = Row();
            Setup(posterOpenButton, Loc.T("Ordner öffnen", "Open folder"), (s, e) => Run(() => PosterFolder.Open(game)));
            Setup(posterChooseButton, Loc.T("Anderen Ordner wählen …", "Choose another folder …"), (s, e) => ChoosePosterFolder());
            Setup(posterShortcutButton, Loc.T("Verknüpfung auf dem Desktop", "Shortcut on the desktop"), (s, e) => PosterShortcut());
            Setup(posterResetButton, Loc.T("Standardordner", "Default folder"), (s, e) => ResetPosterFolder());
            posterRow.Controls.AddRange(new Control[] { posterOpenButton, posterChooseButton, posterShortcutButton, posterResetButton });
            posterTable.Controls.Add(posterRow);
            posterTable.Controls.Add(new Label
            {
                Text = Loc.T("Bilder als PNG oder JPG hineinlegen; sie erscheinen nach dem nächsten Spielstart an den Postern der Station.",
                    "Put pictures (PNG or JPG) in there; they show up on the station's posters after the next game start."),
                AutoSize = true, MaximumSize = new Size(700, 0), ForeColor = SystemColors.GrayText,
            });
            posterBox.Controls.Add(posterTable);
            root.Controls.Add(posterBox);

            // Progress and log
            progress.Dock = DockStyle.Fill;
            progress.Height = 16;
            progress.Margin = new Padding(3, 8, 3, 3);
            root.Controls.Add(progress);
            logBox.Multiline = true;
            logBox.ReadOnly = true;
            logBox.ScrollBars = ScrollBars.Vertical;
            logBox.Dock = DockStyle.Fill;
            logBox.BackColor = SystemColors.Window;
            root.Controls.Add(logBox);

            for (var i = 0; i < root.Controls.Count - 1; i++) root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        }

        private static GroupBox Group(string title) =>
            new GroupBox { Text = title, Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(8), Margin = new Padding(3, 3, 3, 8) };

        private static FlowLayoutPanel Stack() =>
            new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Dock = DockStyle.Fill };

        private static FlowLayoutPanel Row() =>
            new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, WrapContents = true, AutoSize = true, Margin = new Padding(0, 4, 0, 0) };

        private static void Setup(Button button, string text, EventHandler click)
        {
            button.Text = text;
            button.AutoSize = true;
            button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            button.Padding = new Padding(6, 2, 6, 2);
            button.Click += click;
        }

        // --- Start ---

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Task.Run(() => SelfUpdater.CleanUp());
            if (args.Contains(SelfUpdater.AfterUpdateArgument))
                Log(Loc.T($"Launcher auf {SelfUpdater.Current} aktualisiert.", $"Launcher updated to {SelfUpdater.Current}."));

            var fromArgs = ArgValue("--game");
            var saved = settings.Get("GameFolder");
            if (fromArgs != null && GameLocator.Normalize(fromArgs) != null) SetGame(GameLocator.Normalize(fromArgs), false);
            else if (saved != null && GameLocator.IsGameFolder(saved)) SetGame(saved, false);
            else FindGame(false);
            FetchReleases();
        }

        private string ArgValue(string name)
        {
            var i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        // --- Game ---

        private void FindGame(bool userAsked)
        {
            var found = GameLocator.FindAll();
            if (found.Count == 0)
            {
                if (userAsked)
                    MessageBox.Show(this, Loc.T("Das Spiel wurde nicht gefunden. Bitte den Spielordner von Hand wählen (der Ordner mit Shipbreaker.exe).",
                        "The game was not found. Please choose the game folder by hand (the folder with Shipbreaker.exe)."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                SetGame(null, false);
                return;
            }
            if (found.Count > 1) Log(Loc.T($"{found.Count} Spielordner gefunden, nehme den ersten.", $"Found {found.Count} game folders, using the first."));
            SetGame(found[0].Folder, true);
        }

        private void ChooseGame()
        {
            using (var dialog = new FolderBrowserDialog
            {
                Description = Loc.T("Den Ordner von Hardspace: Shipbreaker wählen (mit Shipbreaker.exe)", "Choose the folder of Hardspace: Shipbreaker (with Shipbreaker.exe)"),
                SelectedPath = game ?? "",
                ShowNewFolderButton = false,
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                var folder = GameLocator.Normalize(dialog.SelectedPath);
                if (folder == null)
                {
                    MessageBox.Show(this, GameLocator.IsProtectedStoreFolder(dialog.SelectedPath)
                            ? Loc.T("Die Xbox-/Game-Pass-Version lässt sich leider nicht modden.", "The Xbox / Game Pass version cannot be modded.")
                            : Loc.T("In diesem Ordner liegt kein Hardspace: Shipbreaker (Shipbreaker.exe fehlt).", "This folder does not hold Hardspace: Shipbreaker (Shipbreaker.exe is missing)."),
                        Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                SetGame(folder, true);
            }
        }

        private void SetGame(string folder, bool save)
        {
            game = folder;
            if (save) settings.Set("GameFolder", folder);
            if (folder != null) Log(Loc.T($"Spielordner: {folder}", $"Game folder: {folder}"));
            RefreshStatus();
        }

        private void StartGame()
        {
            if (game == null) return;
            Run(() =>
            {
                if (GameLocator.GuessStore(game) == GameStore.Steam) Process.Start("steam://rungameid/" + LauncherConfig.SteamAppId);
                else Process.Start(new ProcessStartInfo(Path.Combine(game, LauncherConfig.GameExe)) { WorkingDirectory = game });
            });
        }

        // --- Status ---

        private void RefreshStatus()
        {
            if (game == null)
            {
                gameLabel.Text = Loc.T("Spiel nicht gefunden – bitte den Ordner wählen.", "Game not found – please choose its folder.");
                status = null;
            }
            else
            {
                var store = GameLocator.GuessStore(game);
                gameLabel.Text = game + (store == GameStore.Manual ? "" : $"   ({store})");
                status = new ModInstaller(game).Status();
            }

            if (status == null) installedLabel.Text = "";
            else if (!status.Installed) installedLabel.Text = Loc.T("Nicht installiert", "Not installed");
            else installedLabel.Text = Loc.T("Installiert: ", "Installed: ") + (status.Version?.ToString() ?? "?")
                + (status.ByLauncher ? "" : Loc.T("  (von Hand installiert)", "  (installed by hand)"));

            var warnings = new List<string>();
            if (status?.DeveloperBuild == true)
                warnings.Add(Loc.T("In BepInEx\\scripts liegt eine Entwickler-Version (ShipbreakerVR.dll). Sie wird zusätzlich geladen; der Launcher lässt sie unberührt.",
                    "There is a developer build in BepInEx\\scripts (ShipbreakerVR.dll). It loads in addition; the launcher leaves it alone."));
            if (status?.LeftoverBackup == true)
                warnings.Add(Loc.T($"Im Spielordner liegt eine Sicherung von einem abgebrochenen Vorgang ({FileTransaction.BackupFolderName}). Sie kann gelöscht werden, wenn das Spiel läuft.",
                    $"The game folder holds a backup from an interrupted run ({FileTransaction.BackupFolderName}). It can be deleted once the game works."));
            if (status?.ChangedFiles.Count > 0)
                warnings.Add(Loc.T($"{status.ChangedFiles.Count} Datei(en) der Mod fehlen oder wurden verändert (z. B. {status.ChangedFiles[0]}). „Neu installieren“ repariert das.",
                    $"{status.ChangedFiles.Count} file(s) of the mod are missing or changed (e.g. {status.ChangedFiles[0]}). \"Reinstall\" repairs that."));
            warningLabel.Text = string.Join("\n", warnings);
            warningLabel.Visible = warnings.Count > 0;

            if (game != null)
            {
                var folder = PosterFolder.Current(game);
                var count = PosterFolder.PictureCount(folder);
                posterLabel.Text = folder + "\n" + Loc.T($"{count} Bild(er)", $"{count} picture(s)")
                    + (PosterFolder.IsRedirected(game) ? "" : Loc.T("  ·  Standardordner im Spielordner", "  ·  default folder in the game folder"));
            }
            else posterLabel.Text = "";

            UpdateButtons();
        }

        private ReleaseFile SelectedFile => (versionBox.SelectedItem as VersionItem)?.File;

        private sealed class VersionItem
        {
            public ReleaseFile File;
            public string Label;
            public override string ToString() => Label;
        }

        private static bool IsTestVersion(ReleaseFile f) => f.Prerelease || f.Version.Suffix.Length > 0;

        private void FillVersions()
        {
            var previous = SelectedFile?.Version;
            versionBox.Items.Clear();
            var shown = modFiles.Where(f => prereleaseBox.Checked || !IsTestVersion(f)).ToList();
            var newest = shown.FirstOrDefault(f => !IsTestVersion(f)) ?? shown.FirstOrDefault();
            foreach (var f in shown)
            {
                var label = f.Version.ToString();
                if (f == newest) label += Loc.T("  (neueste)", "  (latest)");
                if (IsTestVersion(f)) label += Loc.T("  (Test)", "  (test)");
                if (status?.Version != null && f.Version.Same(status.Version)) label += Loc.T("  · installiert", "  · installed");
                versionBox.Items.Add(new VersionItem { File = f, Label = label });
            }
            var select = versionBox.Items.Cast<VersionItem>().FirstOrDefault(i => previous != null && i.File.Version.Same(previous))
                ?? versionBox.Items.Cast<VersionItem>().FirstOrDefault(i => i.File == newest);
            if (select != null) versionBox.SelectedItem = select;
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            var hasGame = game != null && !busy;
            findGameButton.Enabled = chooseGameButton.Enabled = !busy;
            startGameButton.Enabled = hasGame;
            var selected = SelectedFile;
            installButton.Enabled = hasGame && selected != null;
            if (selected == null || status == null || !status.Installed) installButton.Text = Loc.T("Installieren", "Install");
            else if (selected.Version > status.Version) installButton.Text = Loc.T($"Aktualisieren auf {selected.Version}", $"Update to {selected.Version}");
            else if (selected.Version.Same(status.Version)) installButton.Text = Loc.T("Neu installieren", "Reinstall");
            else installButton.Text = Loc.T($"Zurück auf {selected.Version}", $"Go back to {selected.Version}");
            uninstallButton.Enabled = hasGame && status?.Installed == true;
            zipButton.Enabled = hasGame;
            reloadButton.Enabled = !busy;
            versionBox.Enabled = !busy;
            notesLink.Enabled = selected != null;
            posterOpenButton.Enabled = posterChooseButton.Enabled = posterShortcutButton.Enabled = hasGame;
            posterResetButton.Enabled = hasGame && PosterFolder.IsRedirected(game);
            updateButton.Enabled = !busy;
        }

        // --- Releases ---

        private async void FetchReleases()
        {
            Log(Loc.T($"Suche Versionen auf GitHub ({config.ModRepo}) …", $"Looking for versions on GitHub ({config.ModRepo}) …"));
            try
            {
                var mod = await GitHubReleases.List(config.ModRepo, CancellationToken.None);
                modFiles = GitHubReleases.ModFiles(mod);
                Log(Loc.T($"{modFiles.Count} Versionen gefunden.", $"Found {modFiles.Count} versions."));
                var launcher = config.LauncherRepo == config.ModRepo ? mod : await GitHubReleases.List(config.LauncherRepo, CancellationToken.None);
                var newest = GitHubReleases.LauncherFiles(launcher).FirstOrDefault(f => !f.Prerelease || prereleaseBox.Checked);
                launcherUpdate = newest != null && newest.Version > SelfUpdater.Current ? newest : null;
                if (launcherUpdate != null)
                {
                    updateLabel.Text = Loc.T($"Eine neue Version des Launchers ist da: {launcherUpdate.Version} (diese: {SelfUpdater.Current})",
                        $"A new launcher version is available: {launcherUpdate.Version} (this one: {SelfUpdater.Current})");
                    updateBanner.Visible = true;
                }
            }
            catch (LauncherException ex) { Log(ex.Message); }
            catch (Exception ex) { Log(Loc.T("GitHub nicht erreichbar: ", "GitHub not reachable: ") + ex.GetBaseException().Message); }
            FillVersions();
        }

        // --- Actions ---

        private bool ConfirmDeveloperBuild()
        {
            if (status?.DeveloperBuild != true) return true;
            return MessageBox.Show(this, Loc.T("In BepInEx\\scripts liegt eine Entwickler-Version der Mod. Beide zusammen laden die Mod doppelt. Trotzdem installieren?",
                    "There is a developer build of the mod in BepInEx\\scripts. Both together load the mod twice. Install anyway?"),
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
        }

        private async void InstallSelected()
        {
            var file = SelectedFile;
            if (file == null || game == null || !ConfirmDeveloperBuild()) return;
            await RunBusy(async () =>
            {
                var zip = Path.Combine(LauncherConfig.DownloadFolder, file.Asset.Name);
                if (File.Exists(zip) && !string.IsNullOrEmpty(file.Asset.Digest) && GitHubReleases.DigestMatches(zip, file.Asset.Digest))
                    Log(Loc.T("Download liegt schon vor.", "Download already there."));
                else
                {
                    Log(Loc.T($"Lade {file.Asset.Name} herunter …", $"Downloading {file.Asset.Name} …"));
                    await GitHubReleases.Download(file.Asset, zip, new Progress<double>(p => progress.Value = (int)(p * 100)), CancellationToken.None);
                }
                progress.Style = ProgressBarStyle.Marquee;
                var installer = new ModInstaller(game);
                var log = new Progress<string>(Log);
                await Task.Run(() => installer.Install(zip, file.Version.ToString(), file.Release.Page, log));
            });
        }

        private async void InstallZip()
        {
            if (game == null || !ConfirmDeveloperBuild()) return;
            string zip;
            using (var dialog = new OpenFileDialog { Filter = "ShipbreakerVR ZIP|*.zip", Title = Loc.T("Release-ZIP wählen", "Choose release ZIP") })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                zip = dialog.FileName;
            }
            await RunBusy(async () =>
            {
                progress.Style = ProgressBarStyle.Marquee;
                var installer = new ModInstaller(game);
                var log = new Progress<string>(Log);
                await Task.Run(() => installer.Install(zip, ModVersion.Find(Path.GetFileName(zip))?.ToString(), zip, log));
            });
        }

        private async void Uninstall()
        {
            if (game == null) return;
            bool removeSettings;
            using (var dialog = new UninstallDialog())
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                removeSettings = dialog.RemoveSettings;
            }
            await RunBusy(async () =>
            {
                progress.Style = ProgressBarStyle.Marquee;
                var installer = new ModInstaller(game);
                var log = new Progress<string>(Log);
                await Task.Run(() => installer.Uninstall(removeSettings, log));
            });
        }

        private async void UpdateLauncher()
        {
            if (launcherUpdate == null) return;
            var ok = false;
            await RunBusy(async () =>
            {
                Log(Loc.T($"Lade Launcher {launcherUpdate.Version} herunter …", $"Downloading launcher {launcherUpdate.Version} …"));
                await SelfUpdater.Update(launcherUpdate, new Progress<double>(p => progress.Value = (int)(p * 100)), CancellationToken.None);
                ok = true;
            });
            if (ok) Close();
        }

        private void ChoosePosterFolder()
        {
            if (game == null) return;
            using (var dialog = new FolderBrowserDialog
            {
                Description = Loc.T("Ordner für die eigenen Poster wählen (oder neu anlegen)", "Choose a folder for your own posters (or create one)"),
                SelectedPath = PosterFolder.IsRedirected(game) ? PosterFolder.Current(game) : PosterFolder.Suggested,
                ShowNewFolderButton = true,
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                Run(() =>
                {
                    var report = PosterFolder.Redirect(game, dialog.SelectedPath);
                    Log(Loc.T($"Poster-Ordner: {dialog.SelectedPath}", $"Poster folder: {dialog.SelectedPath}"));
                    if (report.Length > 0) Log(report);
                    new ModInstaller(game).RefreshRecordText();
                });
                RefreshStatus();
            }
        }

        private void ResetPosterFolder()
        {
            if (game == null) return;
            var old = PosterFolder.Current(game);
            if (MessageBox.Show(this, Loc.T($"Wieder den Standardordner im Spielordner nehmen?\nDie Bilder bleiben in\n{old}",
                    $"Use the default folder in the game folder again?\nThe pictures stay in\n{old}"), Text, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            Run(() =>
            {
                PosterFolder.Reset(game);
                new ModInstaller(game).RefreshRecordText();
            });
            RefreshStatus();
        }

        private void PosterShortcut()
        {
            Run(() =>
            {
                var lnk = PosterFolder.DesktopShortcut(game);
                Log(Loc.T($"Verknüpfung angelegt: {lnk}", $"Shortcut created: {lnk}"));
            });
        }

        // --- Helpers ---

        private async Task RunBusy(Func<Task> action)
        {
            busy = true;
            UpdateButtons();
            progress.Style = ProgressBarStyle.Continuous;
            progress.Value = 0;
            try
            {
                await action();
                progress.Style = ProgressBarStyle.Continuous;
                progress.Value = 100;
            }
            catch (Exception ex)
            {
                progress.Style = ProgressBarStyle.Continuous;
                progress.Value = 0;
                ShowError(ex);
            }
            finally
            {
                busy = false;
                RefreshStatus();
                FillVersions();
            }
        }

        private void Run(Action action)
        {
            try { action(); }
            catch (Exception ex) { ShowError(ex); }
        }

        private void ShowError(Exception ex)
        {
            string message;
            if (ex is LauncherException) message = ex.Message;
            else if (ex is UnauthorizedAccessException)
                message = Loc.T("Kein Schreibzugriff auf den Spielordner. Bitte den Launcher mit Rechtsklick → „Als Administrator ausführen“ starten.",
                    "No write access to the game folder. Please start the launcher with right-click → \"Run as administrator\".");
            else message = ex.GetBaseException().Message;
            Log(Loc.T("Fehler: ", "Error: ") + message);
            File.AppendAllText(logFile, ex + Environment.NewLine);
            MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        private void Log(string line)
        {
            if (InvokeRequired) { BeginInvoke(new Action<string>(Log), line); return; }
            var stamped = DateTime.Now.ToString("HH:mm:ss") + "  " + line;
            logBox.AppendText(stamped + Environment.NewLine);
            try { File.AppendAllText(logFile, DateTime.Now.ToString("yyyy-MM-dd ") + stamped + Environment.NewLine); }
            catch (Exception) { }
        }

        private void OpenUrl(string url)
        {
            if (string.IsNullOrEmpty(url) || !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return;
            Run(() => Process.Start(url));
        }
    }

    // Asks before removing the mod, with the choice to remove its settings too.
    internal sealed class UninstallDialog : Form
    {
        private readonly CheckBox settingsBox = new CheckBox();

        public bool RemoveSettings => settingsBox.Checked;

        public UninstallDialog()
        {
            Text = Loc.T("ShipbreakerVR deinstallieren", "Uninstall ShipbreakerVR");
            Font = new Font("Segoe UI", 9f);
            AutoScaleMode = AutoScaleMode.Dpi;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(12);

            var stack = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false };
            stack.Controls.Add(new Label
            {
                Text = Loc.T("Die Mod wird aus dem Spielordner entfernt; das Spiel startet danach wieder ohne VR.\nEigene Poster und Spielstände bleiben erhalten.",
                    "The mod is removed from the game folder; the game then starts without VR again.\nOwn posters and save games are kept."),
                AutoSize = true, MaximumSize = new Size(440, 0), Margin = new Padding(3, 3, 3, 10),
            });
            settingsBox.Text = Loc.T("Auch die Einstellungen der Mod löschen", "Also delete the mod's settings");
            settingsBox.AutoSize = true;
            stack.Controls.Add(settingsBox);
            var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 12, 0, 0) };
            var cancel = new Button { Text = Loc.T("Abbrechen", "Cancel"), DialogResult = DialogResult.Cancel, AutoSize = true };
            var ok = new Button { Text = Loc.T("Deinstallieren", "Uninstall"), DialogResult = DialogResult.OK, AutoSize = true };
            buttons.Controls.AddRange(new Control[] { cancel, ok });
            stack.Controls.Add(buttons);
            Controls.Add(stack);
            AcceptButton = ok;
            CancelButton = cancel;
        }
    }
}
