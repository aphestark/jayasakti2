using AndroidApps.Models;
using AndroidApps.PageModels;

namespace AndroidApps.Pages;

public partial class MainPage : ContentPage
{
	public MainPage(MainPageModel model)
	{
		InitializeComponent();
		BindingContext = model;
	}
}