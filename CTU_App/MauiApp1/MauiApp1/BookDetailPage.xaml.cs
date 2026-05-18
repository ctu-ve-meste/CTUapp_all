using CtuApp.Models;
using CtuApp.Services;

namespace CtuApp;

public partial class BookDetailPage : ContentPage
{
    private readonly Book _book;
    private readonly BookApiService _apiService;

    // Přidali jsme BookApiService do konstruktoru
    public BookDetailPage(Book book, BookApiService apiService)
    {
        InitializeComponent();
        _book = book;
        _apiService = apiService;
        BindingContext = _book;
    }

    // Předpokládám tvoje indexy: 0 = ChciCist, 1 = Precteno, 2 = Ctu
    private async void OnChciCistClicked(object sender, EventArgs e)
    {
        await ChangeStatusAsync(0);
        ChciCistButton.TextColor = Colors.Black;
        ChciCistButton.BackgroundColor = Color.FromArgb("#dac1ff");
        PraveCtuButton.TextColor = Colors.White;
        PraveCtuButton.BackgroundColor = Colors.Black;
        PrectenoButton.TextColor = Colors.White;
        PrectenoButton.BackgroundColor = Colors.Black;
    }
    private async void OnPraveCtuClicked(object sender, EventArgs e)
    {
        await ChangeStatusAsync(1);
        PraveCtuButton.TextColor = Colors.Black;
        PraveCtuButton.BackgroundColor = Color.FromArgb("#dac1ff");
        ChciCistButton.TextColor = Colors.White;
        ChciCistButton.BackgroundColor = Colors.Black;
        PrectenoButton.TextColor = Colors.White;
        PrectenoButton.BackgroundColor = Colors.Black;
    }
    private async void OnPrectenoClicked(object sender, EventArgs e)
    {
        await ChangeStatusAsync(2);
        PrectenoButton.TextColor = Colors.Black;
        PrectenoButton.BackgroundColor = Color.FromArgb("#dac1ff");
        ChciCistButton.TextColor = Colors.White;
        ChciCistButton.BackgroundColor = Colors.Black;
        PraveCtuButton.TextColor = Colors.White;
        PraveCtuButton.BackgroundColor = Colors.Black;
    }

    private async Task ChangeStatusAsync(int statusIndex)
    {
        // 1. Pojistka: Přidáme do databáze (pokud tam už je, backend jen vrátí Ok)
        await _apiService.AddToTbrAsync(_book.Id);

        // 2. Nyní bezpečně změníme status (protože víme, že záznam existuje)
        bool success = await _apiService.UpdateStatusAsync(_book.Id, statusIndex);

        if (success)
        {
            await DisplayAlert("Uloženo", "Status knihy byl úspěšně aktualizován.", "OK");
        }
        else
        {
            await DisplayAlert("Chyba", "Něco se pokazilo při ukládání.", "OK");
        }
    }
}