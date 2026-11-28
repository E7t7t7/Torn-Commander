# Manual phone orders

This is separate from FFScouter's provider-backed claim polling. No Discord account automation or external reservation is performed.

## Deploy once

A Cloudflare account and Workers subdomain are required. From `PhoneRelay`, use Node and the official Wrangler CLI: `npx wrangler login`, then configure a random 32-byte Base64 installation secret using `npx wrangler secret put INSTALL_KEY`, then `npx wrangler deploy`. The relay refuses requests without this installation key; it is not a Torn/FFScouter key. Review Cloudflare's current free-plan limits before deploying. The source requests SQLite-backed Durable Objects and disables observability. Do not enable request-header logging. No Torn keys are sent to this service.

## Pair and use

In Commander Loss Desk expand Phone → home PC. Enter the deployed HTTPS origin and its installation key. Create a private pairing for the selected account; paste its JSON into FFContractor's Home PC tab. Pair each account separately. Then arm the desired account on the PC. Arming lasts only until Commander closes. On the phone, manually join the external contract first, enter target ID, number of losses, optional cash price and reference, confirm the join and send. Commander must remain open and online.

Orders are AES-256-GCM encrypted with random IVs and ID-associated data. The independent 256-bit mailbox bearer is sent in an Authorization header, never the URL. Relay state expires after one hour; maximum 50 retained orders per mailbox. Encryption does not hide network timing or mailbox size from the host. Treat pairing JSON as a credential. Replacing/removing pairing disconnects the PC from the previous mailbox; retained encrypted messages expire automatically.

The PC verifies API ownership, validates expiry/count/target, saves a profile-bound ordinary Loss Desk order, and durably records one automatic start attempt before starting the existing worker. It will not automatically restart after a crash or failed start. Use Loss Desk controls to review/resume manually. Unused orders expire after one hour. The manual price is a quote, never confirmed payment. Receipts mean imported, not proof of completed losses or paid cash. No live deployment or real fights are required for tests.
