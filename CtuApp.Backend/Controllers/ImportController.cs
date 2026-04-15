using CtuApp.Backend.Services;
using Microsoft.AspNetCore.Mvc;

namespace CtuApp.Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ImportController(BookImportService importService) : ControllerBase
{
    [HttpPost("kosmas")]
    public async Task<IActionResult> RunImport([FromQuery] string fileName = "zbozi.csv")
    {
        // Cesta uvnitř Docker kontejneru (namapováno přes volumes)
        var path = Path.Combine("/app/db_data", fileName);

        if (!System.IO.File.Exists(path))
            return NotFound($"Soubor {fileName} nebyl ve složce /app/db_data nalezen.");

        try
        {
            var importedCount = await importService.ImportCsvAsync(path);

            return Ok(new { Message = "Import dokončen", Count = importedCount });
        }
        catch (Exception ex)
        {
            return StatusCode(500, ex.Message);
        }
    }
}