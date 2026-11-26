/**
 * Config plugin: release build podepsaný upload klíčem z Play Console.
 * Cesta a hesla se čtou z proměnných prostředí (GitHub Secrets) – nic tajného v repu:
 *   CTU_UPLOAD_STORE_FILE, CTU_UPLOAD_STORE_PASSWORD, CTU_UPLOAD_KEY_ALIAS, CTU_UPLOAD_KEY_PASSWORD
 * Bez nich se release podepíše debug klíčem (jen pro lokální ověření buildu, do Play nejde).
 */
const { withAppBuildGradle } = require('expo/config-plugins');

const SIGNING = `
        release {
            if (System.getenv('CTU_UPLOAD_STORE_FILE')) {
                storeFile file(System.getenv('CTU_UPLOAD_STORE_FILE'))
                storePassword System.getenv('CTU_UPLOAD_STORE_PASSWORD')
                keyAlias System.getenv('CTU_UPLOAD_KEY_ALIAS')
                keyPassword System.getenv('CTU_UPLOAD_KEY_PASSWORD')
            }
        }`;

module.exports = function withReleaseSigning(config) {
  return withAppBuildGradle(config, (cfg) => {
    let src = cfg.modResults.contents;
    if (!src.includes("System.getenv('CTU_UPLOAD_STORE_FILE')")) {
      src = src.replace(/signingConfigs\s*\{/, (m) => `${m}${SIGNING}`);
      src = src.replace(
        /(release\s*\{[^}]*?)signingConfig signingConfigs\.debug/,
        "$1signingConfig System.getenv('CTU_UPLOAD_STORE_FILE') ? signingConfigs.release : signingConfigs.debug",
      );
    }
    cfg.modResults.contents = src;
    return cfg;
  });
};
