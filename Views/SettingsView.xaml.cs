using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Attener.Features.Attendance;
using Attener.Features.Settings;
using Attener.Infrastructure.Database;
using Attener.Infrastructure.Dialogs;

namespace Attener.Views;

public partial class SettingsView : UserControl
{
    private readonly SemesterSettingsRepository _settings = new(DatabaseLocation.GetPath());
    private readonly AttendanceRepository _attendance = new(DatabaseLocation.GetPath());
    private readonly DataResetRepository _reset = new(DatabaseLocation.GetPath());
    private readonly AttendanceTargetRepository _target = new(DatabaseLocation.GetPath());

    public SettingsView()
    {
        InitializeComponent();
        RefreshData();
    }

    public void RefreshData()
    {
        var startDate = _settings.GetSemesterStartDate();
        SemesterStartPicker.SelectedDate = startDate?.ToDateTime(TimeOnly.MinValue);
        GenerationMessage.Text = "";
        TargetBox.Text = _target.GetTarget().ToString(CultureInfo.InvariantCulture);
        TargetMessage.Text = "";
    }

    private void SaveTarget_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(TargetBox.Text.Trim().TrimEnd('%'), NumberStyles.None, CultureInfo.InvariantCulture, out var percent)
            || percent < AttendanceTargetRepository.MinTarget || percent > AttendanceTargetRepository.MaxTarget)
        {
            InAppDialogService.Show(this,
                $"Enter a whole number between {AttendanceTargetRepository.MinTarget} and {AttendanceTargetRepository.MaxTarget}.",
                "Check the target", MessageBoxButton.OK, MessageBoxImage.Information);
            TargetBox.Text = _target.GetTarget().ToString(CultureInfo.InvariantCulture);
            return;
        }

        _target.SaveTarget(percent);
        TargetBox.Text = percent.ToString(CultureInfo.InvariantCulture);
        TargetMessage.Text = $"Attendance target saved: {percent}%.";
    }

    private void TargetBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Enter)
            SaveTarget_Click(sender, e);
    }

    private void GenerateRecords_Click(object sender, RoutedEventArgs e)
    {
        if (SemesterStartPicker.SelectedDate is not DateTime selectedDate)
        {
            InAppDialogService.Show(this, "Choose the semester start date first.", "Date required",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var startDate = DateOnly.FromDateTime(selectedDate);
        var today = DateOnly.FromDateTime(DateTime.Today);

        // Moving the start later removes everything before it, so ask first.
        var (total, marked) = _attendance.CountRecordsBefore(startDate);
        var deleted = 0;
        if (total > 0)
        {
            var answer = InAppDialogService.Show(this,
                $"Moving the semester start to {startDate:dd MMM yyyy} will permanently delete {total} attendance record(s) before that date" +
                (marked > 0 ? $", including {marked} you already marked" : "") +
                ".\n\nThis cannot be undone. Continue?",
                "Delete earlier records?", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            if (answer != MessageBoxResult.Yes)
            {
                RefreshData();
                return;
            }
            deleted = _attendance.DeleteRecordsBefore(startDate);
        }

        _settings.SaveSemesterStartDate(startDate);
        var created = _attendance.GenerateMissingBetween(startDate, today);

        var deletedNote = deleted > 0 ? $" {deleted} earlier record(s) were deleted." : "";
        GenerationMessage.Text = startDate > today
            ? "The semester start is in the future. Historical records will be generated when that date arrives." + deletedNote
            : $"Semester start saved. {created} pending class record(s) were created; existing attendance was preserved.{deletedNote}";
    }

    private void DeleteAllData_Click(object sender, RoutedEventArgs e)
    {
        if (!ConfirmDeleteAll())
            return;

        try
        {
            _reset.DeleteAllData();
        }
        catch (Exception ex)
        {
            InAppDialogService.Show(this, $"Could not delete the data. {ex.Message}", "Delete failed",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        RefreshData();
        InAppDialogService.Show(this, "All data has been deleted.", "Done",
            MessageBoxButton.OK, MessageBoxImage.Information);
    }

    // The red button only turns on after the user types DELETE exactly.
    private bool ConfirmDeleteAll()
    {
        var input = new TextBox { Width = 300, Margin = new Thickness(0, 12, 0, 16), HorizontalAlignment = HorizontalAlignment.Left };

        var confirm = new Button
        {
            Content = "Delete everything",
            Padding = new Thickness(14, 7, 14, 7),
            IsEnabled = false,
            Background = (Brush)FindResource("DangerBrush"),
            Foreground = (Brush)FindResource("OnDangerTextBrush"),
            BorderThickness = new Thickness(0),
            Cursor = System.Windows.Input.Cursors.Hand
        };
        var cancel = new Button
        {
            Content = "Cancel",
            Padding = new Thickness(14, 7, 14, 7),
            Margin = new Thickness(0, 0, 8, 0),
            IsCancel = true,
            BorderThickness = new Thickness(0),
            Cursor = System.Windows.Input.Cursors.Hand
        };

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(cancel);
        buttons.Children.Add(confirm);

        var panel = new StackPanel { Margin = new Thickness(20) };
        panel.Children.Add(new TextBlock
        {
            Text = "Delete all data",
            FontSize = 18,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 16)
        });
        panel.Children.Add(new TextBlock
        {
            Text = "This permanently deletes all subjects, timetable entries, attendance records and settings.",
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 340
        });
        panel.Children.Add(new TextBlock
        {
            Text = "Type DELETE to confirm.",
            Foreground = (Brush)FindResource("SecondaryTextBrush"),
            Margin = new Thickness(0, 12, 0, 0)
        });
        panel.Children.Add(input);
        panel.Children.Add(buttons);

        input.TextChanged += (_, _) => confirm.IsEnabled = string.Equals(input.Text.Trim(), "DELETE", StringComparison.Ordinal);
        cancel.Click += (_, _) => InAppDialogService.CloseCustom(this, false);
        confirm.Click += (_, _) => InAppDialogService.CloseCustom(this, true);

        return InAppDialogService.ShowCustom(this, panel, input) == true;
    }
}