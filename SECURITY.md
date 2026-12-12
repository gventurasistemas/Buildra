# Security

This pre-alpha is for trusted local project authors and disposable databases only. SQL models and templates are executable trusted project code, not a sandbox. Do not expose the CLI, future API or database credentials to untrusted inputs.

Use least-privilege database credentials, encrypted connections and environment/approved secret providers. Never commit or publish secrets, customer data, connection strings, compiled SQL containing secrets or production artifacts. Report a suspected credential leak by revoking/rotating it through the owning system; do not paste it into a ticket.

No public vulnerability-reporting channel is configured. Until maintainers publish a private channel, authorized collaborators must report vulnerabilities privately to the project owner through the approved workspace and must not disclose exploit details publicly. A public release is blocked until a private reporting process, response ownership and supported-version policy are documented.
