# Malý kontejner pro noční zálohu Postgresu do Cloudflare R2.
# Verze pg_dump musí odpovídat (nebo být vyšší než) serveru postgres:16.
FROM postgres:16-alpine
RUN apk add --no-cache aws-cli tzdata age
COPY backup.sh /usr/local/bin/backup.sh
RUN chmod +x /usr/local/bin/backup.sh
ENTRYPOINT ["/usr/local/bin/backup.sh"]
