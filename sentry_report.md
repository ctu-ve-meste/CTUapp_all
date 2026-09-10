\### Chyby (Production, 7 dní)







| Soubor / Modul | Metoda | Typ výjimky | Počet výskytů |



|---|---|---|---|



| Controllers/BooksController.cs | BooksController.GetCover | System.Net.Http.HttpRequestException | 9 |



| NkpDownloadService (aleph.nkp.cz) | – | System.Net.Http.HttpRequestException | 1 |



| Services/NkpDownloadService.cs | NkpDownloadService.DownloadFileSafelyAsync (ř. 86) | System.Net.Http.HttpRequestException | 1 |



| Services/NkpDownloadService.cs | – | – (log zpráva, bez typu výjimky) | 1 |







\### Performance Traces (Production, 7 dní)







| Transakce | Počet | Průměr (ms) | p95 (ms) | p99 (ms) |



|---|---|---|---|---|



| GET /api/Books/cover/{ean} | 513 | 174 | 915 | 1478 |



| GET /robots.txt | 109 | 2 | 4 | 31 |



| GET /sitemap.xml | 104 | 1 | 3 | 4 |



| GET / | 97 | 1 | 3 | 4 |



| GET /api/Books/search | 81 | 812 | 4748 | 6622 |



| GET /api/UserStreak | 47 | 191 | 1087 | 2383 |



| GET /api/UserBooks/list | 38 | 66 | 400 | 505 |



| POST /api/UserBooks/add | 25 | 71 | 378 | 598 |



| GET /api/Books/dating | 23 | 806 | 1760 | 1937 |



| BookDatingPage.LoadBooks | 23 | 1470 | 2645 | 3023 |



| POST /api/UserStreak/read | 18 | 83 | 433 | 550 |



| PUT /api/UserBooks/{bookId}/status | 12 | 47 | 186 | 19

