# Nasazení backendu na .NET 10 (před mergem PR #4)

Backend z větve `ccr-cac3404c-mxboz1` jde nasadit hned. **API se nemění** a **schéma databáze se nemění**
(žádná nová migrace), takže na novém backendu dál funguje i stávající MAUI appka z Play Store a návrat zpět
je jednoduchý.

Co se mění: .NET 10 v Docker image, healthcheck Postgresu (backend startuje až po zdravé DB), nová služba
`ctu-db-backup` (noční záloha do R2) a oprava negativní cache obálek.

## 1. Záloha databáze (vždy před nasazením)

V adresáři s `docker-compose.yml` (`CtuApp.Backend/` v repu na serveru):

```bash
docker exec ctu-db pg_dump -U postgres -Fc knihy_db > ~/zaloha_knihy_db_$(date +%F).dump
ls -lh ~/zaloha_knihy_db_*.dump    # zkontroluj, že soubor není prázdný
```

## 2. Nasazení

```bash
cd <repo>/CtuApp.Backend
git fetch origin
git checkout ccr-cac3404c-mxboz1
git pull
docker compose up -d --build
```

`.env` zůstává stejný. Volitelně do něj doplň `R2_*` (viz `.env.example`), jinak služba `ctu-db-backup` jen
každou noc zaloguje „chybí R2_…“ a backend to nijak neovlivní.

## 3. Kontrola

```bash
docker compose ps                                   # ctu-db (healthy), ctu-app-backend Up
docker logs ctu-app-backend 2>&1 | grep -E "Application started|Migrat|fail" | tail
curl -s https://cvm.vzdyonline.cz/api/akce | head -c 200; echo
curl -s https://cvm.vzdyonline.cz/api/filter; echo
```

Pak otevři stávající appku z Play Store a testovací „Čtu (DEV)“ – Deník, Polička, Akce musí fungovat.

## 4. Vyčištění chybné negativní cache obálek (BUGS 19)

Starý backend si po výpadcích natrvalo zapamatoval „kniha nemá obálku“. Nový to už nedělá, staré záznamy smaž:

```bash
find ./covers -name '*.notfound' | wc -l    # kolik jich je
find ./covers -name '*.notfound' -delete    # bezpečné: obálky se při dalším zobrazení dohledají znovu
```

## 5. Návrat zpět (kdyby něco nešlo)

```bash
cd <repo>/CtuApp.Backend
git checkout master
docker compose up -d --build
```

Databáze se nemění, takže stačí vrátit kód. Záloha z kroku 1 je jen pojistka
(`docker exec -i ctu-db pg_restore -U postgres -d knihy_db --clean < zaloha.dump`).

## Po mergi PR #4

Na serveru přepnout zpět na `master` (`git checkout master && git pull && docker compose up -d --build`).
