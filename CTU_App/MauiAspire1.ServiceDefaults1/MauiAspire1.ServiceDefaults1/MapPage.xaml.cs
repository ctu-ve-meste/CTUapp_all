using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using System.Text.Json;
using CommunityToolkit.Maui.Maps;
using Microsoft.Maui.Controls.Maps;
using Microsoft.Maui.Maps;
namespace CtuApp;

public partial class MapPage : ContentPage
{
    protected override async void OnAppearing()
    {
        base.OnAppearing();

        var status = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
        var location = new Location(49.8164311, 15.4879039); //CR
        var mapSpan = MapSpan.FromCenterAndRadius(location, Distance.FromKilometers(350));
        CTUMap.MoveToRegion(mapSpan);
        var pin = new Pin
        {
            Label = "ÈtuX",
            Address = "Klub a restaurace Stolárna",
            Type = PinType.Place,
            Location = new Location(49.679408, 18.353542),
        };
        CTUMap.Pins.Add(pin);
    }
    public MapPage()
    {
        InitializeComponent();
    }
    private void OnMapButtonClicked(object sender, EventArgs e)
    {
    }
    private void OnHomeButtonClicked(object sender, EventArgs e)
    {
        Navigation.PushAsync(new MainPage());
    }
}
