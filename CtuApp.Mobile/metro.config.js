// Sentry: debug ID pro source mapy (bez SENTRY_AUTH_TOKEN se nic nenahrává).
const { getSentryExpoConfig } = require('@sentry/react-native/metro');

module.exports = getSentryExpoConfig(__dirname);
