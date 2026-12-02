# Sandbox payment sample

This MVC sample targets the Kopo Kopo **sandbox in all build configurations**. Use only test data and sandbox credentials; no actual money moves and no STK PIN prompt is sent. It is an unauthenticated local demonstration, not a production application. Do not expose it or put it behind a reverse proxy: payment initiation and status actions accept loopback connections only, and the other sample actions are not access controlled.

1. [Create a sandbox account](https://developers.kopokopo.com/guides/sandbox-setup/) and verify its email. An unverified account returns `InvalidAccountStatus` / HTTP 401. Obtain the sandbox client ID and secret, and a sandbox till or Online Payment account number from the dashboard.
2. Install the .NET SDK matching the sample project. Configure credentials using environment variables in the process running the sample; do not commit them:

   ```powershell
   $env:KopokopoApiConfiguration__ClientId = '<sandbox client id>'
   $env:KopokopoApiConfiguration__ClientSecret = '<sandbox client secret>'
   dotnet run --project Samples\KopokopoSdk.Web\KopokopoSdk.Web.csproj
   ```

3. Open the local URL printed by the app and choose **Sandbox STK payment**. Enter test names, a test phone in `+254` format, a positive whole-KES amount, sandbox till/account, and a public HTTPS callback URL you control. The sample does **not** implement an incoming-payment callback receiver; localhost is not reachable by Kopo Kopo. Use a securely controlled HTTPS receiver if you want to inspect callbacks; do not use the existing Buy Goods webhook endpoint for this different payload.
4. Submit once. The request being accepted is not proof of success. Save the returned request ID and use **Payment status** to query it again. The page shows the current status, transaction details where available, and returned event errors. The result is asynchronous; check again later when no result is available. If a submission times out or returns no usable location, check the sandbox dashboard before retrying to avoid duplicate requests.

The sample uses the SDK for OAuth and status lookup and sends initiation directly to the documented `api/v2/incoming_payments` endpoint. It deliberately does not use the SDK's STK POST helper because its transient retry behavior could submit a payment more than once. The sample makes one attempt and validates the returned sandbox Location before extracting its ID. No arbitrary status URL is fetched. API and validation errors are displayed; credentials and tokens are never put into the form or URL. Tokens are cached in process no longer than their reported lifetime. This sample does not persist payment history or emulate payment outcomes locally.

See the [STK guide](https://developers.kopokopo.com/guides/receive-money/mpesa-stk.html), [payment status guide](https://developers.kopokopo.com/guides/receive-money/check-payment-request-status.html), and [webhook guide](https://developers.kopokopo.com/guides/webhooks/). Callbacks require HTTPS and should be authenticated and processed idempotently; the sample's existing Buy Goods webhook is not a complete incoming-payment callback implementation.
