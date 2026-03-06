using Microsoft.AspNetCore.Mvc;
using CtuApp.Backend.Models;

namespace CtuApp.Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AkceController : ControllerBase
{
    [HttpGet]
    public IEnumerable<Akce> Get()
    {
        return new List<Akce>
        {
            new Akce
            {
                Nazev = "ČtuX",
                Popis = "Pozvali jsme na jedno místo 9 čtenářek a čtenářů.\r\nKaždý a každá z nich bude mít 15 minut na to:\r\n- aby Vás nadchl(a) pro čtení\r\n- ukázal(a) vlastní cestu čtenářským lesem\r\n- inspiroval(a) k přečtení svých oblíbených titulů.",
                Obrazek = "https://drive.google.com/thumbnail?id=1_j-l0XBIUj7qm2mpjwOuyK2Y8ZOwnLnj&sz=w800",
                WebUrl = "https://sites.google.com/view/ctu-ve-meste/ctux",
                Lat = 49.679408,
                Lng = 18.353542,
                Datum = new DateTime(2026, 1, 24),
                Rocnik = "3"
            },
            new Akce()
            {
                Nazev = "Čtení Lysé hoře",
                Popis = "Od 17:00 na Modré lávce přes Ostravici (k OC Frýda) otočeni směrem ke krásnému beskydskému obzoru, který neodmyslitelně patří k našemu městu, budeme číst, recitovat a klidně i zpívat poctu královské Lysé hoře. Přineste si s sebou svou oblíbenou báseň či jakýkoliv text, který budete chtít přečíst.",
                Obrazek = "https://drive.google.com/thumbnail?id=1-vOBW9F6GwTTj6AawekIsd5sSIwbUD60&sz=w800",
                WebUrl = "https://sites.google.com/view/ctu-ve-meste/fr%C3%BDdek-m%C3%ADstek/uplynul%C3%A9-akce/%C4%8Dten%C3%AD-lys%C3%A9-ho%C5%99e?authuser=0",
                Lat = 49.6813050,
                Lng = 18.3452011,
                Datum = new DateTime(2025, 4, 29),
                Rocnik = "2"
            },
            new Akce()
            {
                Nazev = "Čtu si v autobusi",
                Popis = "Čtenářská jízda z Místku do Frýdku a zpět za účasti čtenářů a knih. Během čekání na zpáteční jízdu se můžete schovat do parku či spřátelené kavárny",
                Obrazek = "https://drive.google.com/thumbnail?id=15-Z1YRSMZ7DRJONTPM9eqyt1XUAOcvHS&sz=w800",
                WebUrl = "https://sites.google.com/view/ctu-ve-meste/fr%C3%BDdek-m%C3%ADstek/uplynul%C3%A9-akce/%C4%8Dtu-si-v-autobusi?authuser=0",
                Lat = 49.6690244,
                Lng = 18.3480775,
                Datum = new DateTime(2024, 9, 5),
                Rocnik = "1"
            }
        };
    }
}