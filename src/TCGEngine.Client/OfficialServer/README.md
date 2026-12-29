# An official server for your own build

A build can name one server that its players reach without typing an address. Put `official-server.json` into this folder before
building:

```json
{
  "address": "wss://example.org:5000/ws",
  "certificates": []
}
```

- `address` must be a TLS address (`wss://`). The game never shows it; the entry is called "Official server".
- `certificates` is for a server with a certificate of its own instead of one from a public authority: the SHA-256 fingerprints of
  the certificates the game may accept there (`openssl x509 -in server.crt -outform DER | sha256sum`). Name a spare one as well.

Without the file the game asks for an address, as before. Start the server with `--certificate` and `--certificate-key`, and with the
limits that `--help` lists for a server on the internet.
