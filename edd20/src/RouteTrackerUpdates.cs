using System;
using System.Drawing;
using System.Windows.Forms;
using RouteTrackerCommander;
namespace EDDiscovery.UserControls
{
    public partial class CommanderSurveyorPanel
    {
        private ExtendedControls.ExtButton updateButton;
        private Timer updateTimer;
        private bool updateCheckRunning, updatesClosed;
        private ReleaseUpdate availableUpdate;
        private const string UpdateSetting = "RouteTrackerCommander_UpdateChecksEnabled";
        private void InitializeUpdateButton()
        {
            string checkForUpdates = "&Check for Updates".Localize();
            string checkButtonText = checkForUpdates.Replace("&", "");
            updateButton = new ExtendedControls.ExtButton { Name = "updateButton", Image = EDDiscovery.Icons.Controls.Refresh,
                Size = new Size(28, 28), Margin = new Padding(3, 1, 3, 1), FlatStyle = FlatStyle.Flat,
                AccessibleName = checkButtonText, UseVisualStyleBackColor = false };
            toolTip.SetToolTip(updateButton, checkButtonText);
            updateButton.Click += (sender, args) => { if (availableUpdate != null) ShowAvailableUpdate(); else CheckForDlcUpdates(true); };
            var menu = new ContextMenuStrip(); components.Add(menu);
            var automatic = new ToolStripMenuItem("Automatically check for updates".Localize("Sprawdzaj aktualizacje automatycznie")) { CheckOnClick = true };
            automatic.Click += (sender, args) => EliteDangerousCore.DB.UserDatabase.Instance.PutSetting(UpdateSetting, automatic.Checked);
            menu.Items.Add(automatic); menu.Items.Add(checkForUpdates, null, (sender, args) => CheckForDlcUpdates(true));
            menu.Opening += (sender, args) => automatic.Checked = EliteDangerousCore.DB.UserDatabase.Instance.GetSetting(UpdateSetting, true);
            updateButton.ContextMenuStrip = menu;
            panelControls.Controls.Add(updateButton);
            panelControls.Controls.SetChildIndex(updateButton, panelControls.Controls.GetChildIndex(copyRouteTargetButton) + 1);
            updateTimer = new Timer(components) { Interval = 12 * 60 * 60 * 1000 };
            updateTimer.Tick += (sender, args) => CheckAutomaticUpdates();
            Disposed += (sender, args) => StopUpdateChecks();
        }
        private void StartUpdateChecks() { updateTimer.Start(); CheckAutomaticUpdates(); }
        private void CheckAutomaticUpdates()
        {
            if (EliteDangerousCore.DB.UserDatabase.Instance.GetSetting(UpdateSetting, true)) CheckForDlcUpdates(false);
        }
        private void StopUpdateChecks() { updatesClosed = true; updateTimer?.Stop(); }
        private async void CheckForDlcUpdates(bool manual)
        {
            if (updateCheckRunning || updatesClosed || IsDisposed) return;
            updateCheckRunning = true;
            toolTip.SetToolTip(updateButton, "Checking for DLC updates...".Localize("Sprawdzanie aktualizacji wtyczki…"));
            try
            {
                var json = await ReleaseChecker.GetReleases(manual);
                if (updatesClosed || IsDisposed) return;
                availableUpdate = ReleaseChecker.SelectRelease(json, typeof(RouteTrackerCommanderEDDClass).Assembly.GetName().Version, HostAssetSuffix);
                updateButton.Text = availableUpdate == null ? "" : "!";
                string updateStatus = availableUpdate == null ? "No new release found".Localize() :
                    "New Release Available!".Localize() + " (" + availableUpdate.Version.ToString(3) + ")";
                toolTip.SetToolTip(updateButton, updateStatus);
                if (manual) { if (availableUpdate != null) ShowAvailableUpdate(); else MessageBox.Show(this, updateStatus, TrackerTranslation.PanelTitle, MessageBoxButtons.OK, MessageBoxIcon.Information); }
            }
            catch (Exception)
            {
                if (updatesClosed || IsDisposed) return;
                toolTip.SetToolTip(updateButton, "Update check failed — click to retry".Localize("Nie udało się sprawdzić aktualizacji. Kliknij, aby ponowić próbę."));
                if (manual)
                    MessageBox.Show(this, "Could not check GitHub for updates. Check your connection or try again later.".Localize(
                        "Nie udało się sprawdzić aktualizacji na GitHubie. Sprawdź połączenie lub spróbuj ponownie później."),
                        TrackerTranslation.PanelTitle, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            finally { updateCheckRunning = false; }
        }
        private void ShowAvailableUpdate()
        {
            if (availableUpdate == null) return;
            string format = "DLC {0}{1} is available.\n\nChoose the {2} ZIP. Close EDDiscovery before replacing the DLL.\n\nOpen the release page?".Localize(
                "Dostępna jest wersja {0}{1} wtyczki.\n\nWybierz plik ZIP dla {2}. Przed podmianą DLL zamknij EDDiscovery.\n\nOtworzyć stronę wydania?");
            string preview = availableUpdate.Preview ? " (preview)".Localize(" (wersja testowa)") : "";
            string message = String.Format(format, availableUpdate.Version.ToString(3), preview, HostAssetSuffix);
            if (MessageBox.Show(this, message, TrackerTranslation.PanelTitle, MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(availableUpdate.ReleaseUrl) { UseShellExecute = true });
        }
        private const string HostAssetSuffix = "EDD20.x";
    }
}
