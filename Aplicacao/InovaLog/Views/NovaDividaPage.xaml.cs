using InovaLog.ViewModels;

namespace InovaLog.Views;

public partial class NovaDividaPage : ContentPage
{
    public NovaDividaPage(NovaDividaViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}