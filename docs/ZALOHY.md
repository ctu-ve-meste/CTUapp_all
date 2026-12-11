# Šifrované zálohy databáze

Kontejner `ctu-db-backup` každou noc (v `BACKUP_HOUR`, výchozí 3:00) udělá `pg_dump`, **zašifruje ho nástrojem
[age](https://github.com/FiloSottile/age)** a nahraje do Cloudflare R2 jako `db/knihy_db_RRRR-MM-DD_HHMM.dump.age`.
Zálohy starší než `BACKUP_KEEP_DAYS` (30) se mažou. Nešifrovaný dump se nikdy nenahraje: bez `BACKUP_AGE_RECIPIENT`
se záloha přeskočí a zaloguje chybu.

Na serveru je jen **veřejný klíč**. K rozšifrování je potřeba **soukromý klíč**, který drží vlastník
(správce hesel + papírová kopie). Kdo ho ztratí, o zálohy přijde.

## Jednorázové nastavení

Na svém počítači (ne na serveru):

```
age-keygen -o ctuapp-zalohy.key
```

Novější `age` (1.3+) vytvoří post-quantum klíč, jehož veřejná část je dlouhá (přes 1900 znaků, začíná `age1pq1…`). Je to v pořádku, kontejner se zálohami má age 1.3.1. Vypíše `Public key: age1…`. Soubor `ctuapp-zalohy.key` (začíná `AGE-SECRET-KEY-`) ulož do správce hesel a vytiskni
si ho a ulož na bezpečné místo. Nikdy ho nedávej na server ani do Gitu.

Veřejný klíč (řádek `age1…`) dej na server do `.env` ve složce backendu:

```
BACKUP_AGE_RECIPIENT=age1xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx
```

Pak `docker compose up -d --build ctu-db-backup` (první sestavení chvíli trvá, age se kompiluje). Zkouška hned (jedna záloha a konec):

```
docker compose run --rm -e RUN_ONCE=1 ctu-db-backup
```

V logu má být `pg_dump | age → …` a `hotovo`. Starší, nešifrované zálohy (`*.dump`) v bucketu zůstávají. Po ověření, že
obnova funguje, je smaž ručně v R2.

## Obnova

1. Stáhni zálohu z R2 (Cloudflare dashboard → R2 → bucket → `db/` → Download, nebo `aws s3 cp` s endpointem R2).
2. Rozšifruj soukromým klíčem:

   ```
   age -d -i ctuapp-zalohy.key -o knihy_db.dump knihy_db_2026-12-12_0300.dump.age
   ```

3. Obnov do databáze (na serveru, kontejner DB běží; **před obnovou udělej čerstvou zálohu aktuálního stavu**):

   ```
   docker cp knihy_db.dump ctu-db:/tmp/knihy_db.dump
   docker exec -it ctu-db pg_restore -U postgres -d knihy_db --clean --if-exists /tmp/knihy_db.dump
   docker exec ctu-db rm /tmp/knihy_db.dump
   ```

   Pro zkoušku obnovy bez rizika vytvoř nejdřív prázdnou databázi: `createdb -U postgres test_obnova` a obnov do ní
   (`-d test_obnova`, bez `--clean`).
4. **Před otevřením provozu zneplatni obnovené relace a přenosové kódy.** Starší záloha může obsahovat přihlašovací
   údaje a kódy, které se mezitím zrušily (přenos na jiný telefon, výmaz dat). Tento příkaz všem identitám změní verzi
   relace (všechny dosud vydané tokeny přestanou platit; legitimní telefon si nový token vezme tiše se svým
   `DeviceSecret`) a smaže všechny kódy a záznamy o přenosech:

   ```
   docker exec ctu-db psql -U postgres -d knihy_db -c "UPDATE \"DeviceCredentials\" SET \"SessionVersion\" = replace(gen_random_uuid()::text, '-', ''); DELETE FROM transfer_codes; DELETE FROM transfer_claims;"
   ```

   Pozor: obnovený `DeviceSecret` může patřit telefonu, který mezitím identitu předal dál; ten by se po obnově znovu
   přihlásil. Po obnově proto uživatele o chvíli informuj a případné přenosy provedené od data zálohy nech zopakovat.
5. Restartuj backend: `docker compose restart ctu-app-backend`.

## Rotace klíče

Nový pár vytvoř stejným `age-keygen`, na serveru vyměň `BACKUP_AGE_RECIPIENT`. Staré zálohy se rozšifrují jen starým
soukromým klíčem, ten proto neničit, dokud nejsou všechny zálohy jím šifrované smazané.
