// Aspire injects API_HTTP(S) when running through the AppHost; otherwise use the Functions project's own port.
const target = process.env.API_HTTPS || process.env.API_HTTP || 'http://localhost:7008';

module.exports = {
  '/api': {
    target,
    secure: false,
    changeOrigin: true,
  },
};
