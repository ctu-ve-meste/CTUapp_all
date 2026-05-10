using CtuApp.Backend.Attributes;
using CtuApp.Backend.Services;
using Microsoft.AspNetCore.Mvc;

namespace CtuApp.Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
[ApiKey]
public class ImportController(BookImportService oldImportService) : ControllerBase
{
    [HttpPost("euromedia/full")]
    public async Task<IActionResult> RunEuromediaFullImport(
        [FromServices] EuromediaDownloadService downloader,
        [FromServices] EuromediaParserService parser)
    {
        // Dočasná složka pro stažení v rámci Docker kontejneru
        string tempDir = Path.Combine(Directory.GetCurrentDirectory(), "temp_import");
        if (!Directory.Exists(tempDir)) Directory.CreateDirectory(tempDir);

        try
        {
            // --- FÁZE 1: ČÍSELNÍKY ---
            var ciselnikyZip = await downloader.DownloadFeedAsync("C", tempDir);
            if (ciselnikyZip == null) return StatusCode(500, "Selhalo stažení číselníků.");

            await parser.ProcessCiselnikyZipAsync(ciselnikyZip);

            // Úklid po Fázi 1
            if (System.IO.File.Exists(ciselnikyZip)) System.IO.File.Delete(ciselnikyZip);

            // --- FÁZE 2: TITULY ---
            var titulyZip = await downloader.DownloadFeedAsync("T", tempDir);
            if (titulyZip == null) return StatusCode(500, "Selhalo stažení titulů.");

            int booksCount = await parser.ProcessTitulyZipAsync(titulyZip);

            // Úklid po Fázi 2
            if (System.IO.File.Exists(titulyZip)) System.IO.File.Delete(titulyZip);

            return Ok(new { Message = "Euromedia pipeline dokončena úspěšně.", ProcessedBooks = booksCount });
        }
        catch (Exception ex)
        {
            return StatusCode(500, $"Kritická chyba při importu: {ex.Message}");
        }
    }

    [HttpPost("kosmas")]
    public IActionResult RunKosmasImport([FromQuery] string fileName = "zbozi.csv")
    {
        return Ok(new { Message = "Starý CSV import je aktuálně deaktivován." });
    }
}