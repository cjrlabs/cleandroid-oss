using CommunityToolkit.Mvvm.ComponentModel;

namespace CleanDroid.App.ViewModels;

public abstract class ViewModelBase : ObservableObject;

public abstract class PageViewModel : ViewModelBase
{
    public virtual void OnNavigatedTo()
    {
    }

    public virtual void OnNavigatedFrom()
    {
    }
}
