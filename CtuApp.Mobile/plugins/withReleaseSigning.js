/**
 * Config plugin: release build podepsaný upload klíčem z Play Console.
 * Cesta a hesla se čtou z proměnných prostředí (GitHub Secrets) – nic tajného v repu:
 *   CTU_UPLOAD_STORE_FILE, CTU_UPLOAD_STORE_PASSWORD, CTU_UPLOAD_KEY_ALIAS, CTU_UPLOAD_KEY_PASSWORD
 * Bez nich se release APK podepíše debug klíčem (jen pro lokální ověření buildu, do Play nejde).
 * AAB pro Play Store (bundleRelease) bez upload klíče záměrně selže – dřív se tiše podepsal debug klíčem.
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

const GUARD_MARKER = '// ctu: bundleRelease vyžaduje upload klíč';
const GUARD = `
${GUARD_MARKER}
if (gradle.startParameter.taskNames.any { it.toLowerCase().contains('bundle') && it.toLowerCase().contains('release') }) {
    def missing = ['CTU_UPLOAD_STORE_FILE', 'CTU_UPLOAD_STORE_PASSWORD', 'CTU_UPLOAD_KEY_ALIAS', 'CTU_UPLOAD_KEY_PASSWORD']
        .findAll { !System.getenv(it) }
    if (!missing.isEmpty()) {
        throw new GradleException("AAB pro Google Play nejde podepsat: chybí proměnné " + missing.join(', ') + " (upload klíč, viz docs/RELEASE_CHECKLIST.md).")
    }
}
`;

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
    if (!src.includes(GUARD_MARKER)) src += GUARD;
    cfg.modResults.contents = src;
    return cfg;
  });
};
