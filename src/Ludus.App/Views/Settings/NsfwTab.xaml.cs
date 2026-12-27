using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Ludus.App.Controllers;
using Ludus.Domain;

namespace Ludus.App.Views.Settings;

public partial class NsfwTab : UserControl, ITab
{
    private readonly PinController _pin;
    private readonly GeneralController _general;

    public NsfwTab(PinController pin, GeneralController general)
    {
        InitializeComponent();
        (_pin, _general) = (pin, general);
    }

    public void Reload()
    {
        CurrentBox.Clear();
        NewBox.Clear();
        RepeatBox.Clear();
        ErrorText.Text = "";
        var hasPin = _pin.HasPin;
        CurrentPanel.Visibility = RemoveButton.Visibility = hasPin ? Visibility.Visible : Visibility.Collapsed;
        UnlockButton.Visibility = _pin.IsOpen ? Visibility.Collapsed : Visibility.Visible;
        SavePinButton.Content = hasPin ? Texts.Get("pin.change") : Texts.Get("pin.create");
        LimitsPanel.IsEnabled = !hasPin || _pin.IsOpen;

        var settings = _general.Get();
        AttemptsBox.Text = settings.MaxPinAttempts.ToString();
        WaitBox.Text = settings.PinWaitSeconds.ToString();
        MarkBox.IsChecked = settings.MarkAdult;
    }

    private void OnUnlock(object sender, RoutedEventArgs e) => Show(_pin.Unlock(CurrentBox.Password));

    private void OnCurrentKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || _pin.IsOpen) return;
        e.Handled = true;
        Show(_pin.Unlock(CurrentBox.Password));
    }

    private void OnSavePin(object sender, RoutedEventArgs e) => Show(_pin.HasPin
        ? _pin.Change(CurrentBox.Password, NewBox.Password, RepeatBox.Password)
        : _pin.Create(NewBox.Password, RepeatBox.Password));

    private void OnRemove(object sender, RoutedEventArgs e) => Show(_pin.Remove(CurrentBox.Password));

    private void OnSaveLimits(object sender, RoutedEventArgs e) => Show(_general.Save(_general.Get() with
    {
        MaxPinAttempts = GeneralTab.Number(AttemptsBox),
        PinWaitSeconds = GeneralTab.Number(WaitBox),
        MarkAdult = MarkBox.IsChecked == true
    }));

    private void Show(string? error)
    {
        if (error is null) Reload();
        else ErrorText.Text = error;
    }
}
