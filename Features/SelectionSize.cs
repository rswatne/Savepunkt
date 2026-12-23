using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Input;

partial class Savepunkt
{
    // WPF normally consumes wheel events even when a nested viewer cannot scroll.
    sealed class FileListViewer : ScrollViewer
    {
        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            if ((e.Delta > 0 && VerticalOffset > 0) ||
                (e.Delta < 0 && VerticalOffset < ScrollableHeight))
                base.OnMouseWheel(e);
            // Otherwise let the original event bubble to the sources viewer.
        }
    }

    static CancellationTokenSource sizing;

    static void ShowSelectionSize(Plan plan)
    {
        var total = Get<TextBlock>("SelectedSize");
        total.Text = plan.Errors.Count != 0 && plan.Files.Length == 0
            ? "N/A" : SizeText(plan.Total) + (plan.Errors.Count == 0 ? "" : " *");
        total.ToolTip = plan.Files.Length + " unique files after exclusions, including hidden selections." +
            (plan.Errors.Count == 0 ? "" : " Partial total. Check skipped items in Preview.");
    }

    static void RefreshSelectionSize(string[] selected)
    {
        if (SynchronizationContext.Current is System.Windows.Threading.DispatcherSynchronizationContext)
            CalculateSelectionSize(selected);
        else
            Get<TextBlock>("SelectedSize").Dispatcher.BeginInvoke(new Action(() => CalculateSelectionSize(selected)));
    }

    static async void CalculateSelectionSize(string[] selected)
    {
        if (sizing != null) sizing.Cancel();
        var total = Get<TextBlock>("SelectedSize");
        if (selected.Length == 0)
        {
            total.Text = "0 B";
            total.ToolTip = "No sources selected.";
            return;
        }
        total.Text = "Calculating…";
        total.ToolTip = "Total size of selected files after exclusions.";
        using (var request = new CancellationTokenSource())
        {
            sizing = request;
            var token = request.Token;
            try
            {
                await Task.Delay(240, token);
                token.ThrowIfCancellationRequested();
                var profile = new Profile {
                    Paths = selected, Rules = picks.rules, DirectFiles = new List<string>(directFiles).ToArray(),
                    Filters = new Dictionary<string,string[]>(filters, CI),
                    ProjectRoots = new List<string>(projectRoots).ToArray(),
                    SpecialRoots = new List<string>(specialRoots).ToArray()
                };
                var scope = new Scope(profile) { Roots = selected };
                var plan = await Task.Run(() => scope.Scan(token), token);
                if (!token.IsCancellationRequested) ShowSelectionSize(plan);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested) { total.Text = "N/A"; total.ToolTip = ex.Message; }
            }
            finally { if (sizing == request) sizing = null; }
        }
    }
}
