# Malý kontejner pro noční zálohu Postgresu do Cloudflare R2.
# Verze pg_dump musí odpovídat (nebo být vyšší než) serveru postgres:16.

# age ≥ 1.3 umí post-quantum klíče (age-keygen je od 1.3 generuje jako výchozí); balíček age
# v Alpine je jen 1.2.1, proto se age sestaví ze zdrojů (moduly ověřuje Go checksum databáze).
FROM golang:alpine AS age
ENV CGO_ENABLED=0
RUN go install filippo.io/age/cmd/age@v1.3.1

FROM postgres:16-alpine
RUN apk add --no-cache aws-cli tzdata
COPY --from=age /go/bin/age /usr/local/bin/age
COPY backup.sh /usr/local/bin/backup.sh
RUN chmod +x /usr/local/bin/backup.sh
ENTRYPOINT ["/usr/local/bin/backup.sh"]
