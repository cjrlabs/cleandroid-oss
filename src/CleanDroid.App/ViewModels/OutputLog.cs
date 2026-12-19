using System.Text;
using CommunityToolkit.Mvvm.Input;

namespace CleanDroid.App.ViewModels;

/// <summary>The output console shared by EasyDebloat and ProDebloat: what adb answered, package by package.</summary>
public sealed partial class OutputLog : ViewModelBase
{
    /// <summary>Old lines are dropped beyond this, so a long session never slows the TextBox down.</summary>
    private const int MaxLength = 200_000;

    private readonly StringBuilder _text = new();

    public string Text => _text.ToString();

    public bool IsEmpty => _text.Length == 0;

    public void Append(string line)
    {
        _text.Append(line).Append('\n');
        if (_text.Length > MaxLength)
        {
            _text.Remove(0, _text.Length - MaxLength);
        }

        OnPropertyChanged(nameof(Text));
        OnPropertyChanged(nameof(IsEmpty));
    }

    [RelayCommand]
    private void Clear()
    {
        _text.Clear();
        OnPropertyChanged(nameof(Text));
        OnPropertyChanged(nameof(IsEmpty));
    }
}
