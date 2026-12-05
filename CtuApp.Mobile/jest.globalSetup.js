// Testy počítají s pásmem uživatelů (den čtení, připomínky, přechody času) – nezávisle na stroji/CI.
// globalSetup běží před spuštěním workerů, takže ho zdědí všechny testy (funguje i na Windows).
module.exports = () => {
  process.env.TZ = 'Europe/Prague';
};
