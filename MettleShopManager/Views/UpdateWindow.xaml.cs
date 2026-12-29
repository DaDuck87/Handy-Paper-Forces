using System;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using MettleShopManager.Services;

namespace MettleShopManager.Views;

/// <summary>Installs an update while the program stays open: what's new, the current step and a status bar.
/// At 100% it restarts the program. Also shown, without the details, while an updated program opens.</summary>
public partial class UpdateWindow : Window
{
    private readonly UpdateService.UpdateInfo? _info;
    private readonly CancellationTokenSource _cancel = new();
    private bool _running;
    private string _step = "", _phase = "";
    private readonly System.Diagnostics.Stopwatch _phaseClock = new();

    /// <summary>What to say in Settings when the window closed without a restart.</summary>
    public string Outcome { get; private set; } = "";

    public UpdateWindow(UpdateService.UpdateInfo info)
    {
        InitializeComponent();
        _info = info;
        Heading.Text = $"Updating to version {info.Version}";
        SubHeading.Text = $"You have version {UpdateService.CurrentVersion}. The program stays open until the update is ready, then restarts by itself.";
        NotesText.Text = UpdateService.PlainNotes(info.Notes);
        if (NotesText.Text.Length == 0) NotesPanel.Visibility = Visibility.Collapsed;
        Show(new UpdateService.UpdateProgress(0, "Starting..."));
        ContentRendered += async (_, _) => await RunAsync();
    }

    private UpdateWindow()
    {
        InitializeComponent();
        Heading.Text = $"Finishing the update to version {UpdateService.CurrentVersion}";
        SubHeading.Text = "The program opens in a moment. If your database needs upgrading, it is backed up first.";
        NotesPanel.Visibility = CancelButton.Visibility = PercentText.Visibility = Visibility.Collapsed;
        Bar.Value = 100;
        StepText.Text = "Opening...";
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
    }

    /// <summary>Shows the "finishing" window and draws it right away: the start-up work that follows keeps
    /// this thread busy. It ends up in front, but not above messages the start-up may show.</summary>
    public static UpdateWindow ShowFinishing()
    {
        var w = new UpdateWindow { Topmost = true };
        w.Show();
        w.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        w.Topmost = false;
        return w;
    }

    private void Show(UpdateService.UpdateProgress p)
    {
        Bar.Value = Math.Max(Bar.Value, p.Percent);
        PercentText.Text = $"{Math.Floor(Bar.Value):0}%";
        // "Unpacking... 12 of 196 MB" and "Unpacking... 13 of 196 MB" are the same phase.
        var phase = p.Step.Split("...")[0];
        if (phase != _phase) { _phase = phase; _phaseClock.Restart(); }
        _step = p.Step;
        ShowStep();
    }

    /// <summary>The step, and once it takes a while, for how long: the seconds show it is still working.</summary>
    private void ShowStep()
    {
        var s = (int)_phaseClock.Elapsed.TotalSeconds;
        StepText.Text = s < 5 ? _step : s < 60 ? $"{_step} ({s} sec)" : $"{_step} ({s / 60} min {s % 60} sec)";
    }

    private async Task RunAsync()
    {
        if (_running || _info == null) return;
        _running = true;
        var ticker = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        ticker.Tick += (_, _) => { if (_running && !_cancel.IsCancellationRequested) ShowStep(); };
        ticker.Start();
        try
        {
            var progress = new Progress<UpdateService.UpdateProgress>(p => { if (_running && !_cancel.IsCancellationRequested) Show(p); });
            var update = await UpdateService.PrepareAsync(_info, progress, _cancel.Token);
            _running = false;
            CancelButton.IsEnabled = false;
            Show(new UpdateService.UpdateProgress(100, "Ready. Restarting..."));
            await Task.Delay(500); // long enough to see it reach 100%
            try { update.Restart(); }
            catch { update.Cancel(); throw; }
        }
        catch (OperationCanceledException) when (_cancel.IsCancellationRequested)
        {
            _running = false;
            Outcome = $"Update cancelled. You're still on version {UpdateService.CurrentVersion}.";
            Close();
        }
        catch (Exception ex)
        {
            _running = false;
            App.LogError("Update to v" + _info.Version + ": " + ex);
            Outcome = $"The update wasn't installed: {ex.Message}";
            Heading.Text = "The update wasn't installed";
            SubHeading.Text = $"Nothing was changed. You're still on version {UpdateService.CurrentVersion}.";
            StepText.Text = ex.Message;
            StepText.SetResourceReference(ForegroundProperty, "DangerTextBrush");
            NotesPanel.Visibility = Bar.Visibility = PercentText.Visibility = Visibility.Collapsed;
            CancelButton.Content = "Close";
            CancelButton.IsEnabled = true;
        }
        finally { ticker.Stop(); }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!_running) return;
        // Stop first; the window closes once the step in progress has let go.
        e.Cancel = true;
        _cancel.Cancel();
        CancelButton.IsEnabled = false;
        StepText.Text = "Cancelling...";
    }
}
