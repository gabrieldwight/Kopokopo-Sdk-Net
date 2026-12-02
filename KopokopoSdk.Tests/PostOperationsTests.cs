using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using KopokopoSdk;
using KopokopoSdk.Exceptions;
using KopokopoSdk.Requests;
using Xunit;

namespace KopokopoSdk.Tests;

public class PostOperationsTests
{
	private const string Token = "test-access-token";
	private const string Callback = "https://client.example/callback";
	private static Links CallbackLinks() => new() { CallbackUrl = Callback };
	private static KopokopoAccessTokenRequest TokenRequest() => new() { ClientId = "client", ClientSecret = "secret", Token = "token-to-revoke" };

	public static IEnumerable<object[]> StringPostCases()
	{
		yield return Case("revoke", "oauth/revoke", false,
			c => c.RevokeOAuthTokenAsync(TokenRequest(), KopokopoRequestEndpoint.RevokeOAuthToken),
			("client_id", "client"), ("client_secret", "secret"), ("token", "token-to-revoke"));
		yield return Case("bank recipient", "api/v1/pay_recipients", true,
			c => c.PayRecipientBankAccountAsync(new PayRecipientBankAccountRequest { Type = "bank_account", PayRecipient = new BankAccountPayRecipient { AccountName = "Ada", BankBranchRef = "branch", AccountNumber = "987", SettlementMethod = "EFT" } }, Token, KopokopoRequestEndpoint.AddPayRecipient),
			("type", "bank_account"), ("pay_recipient.account_name", "Ada"), ("pay_recipient.bank_branch_ref", "branch"), ("pay_recipient.account_number", "987"), ("pay_recipient.settlement_method", "EFT"));
		yield return Case("till recipient", "api/v1/pay_recipients", true,
			c => c.PayRecipientExternalTillAsync(new PayRecipientExternalTillRequest { Type = "till", PayRecipient = new ExternalTillPayRecipient { TillName = "Shop", TillNumber = "456" } }, Token, KopokopoRequestEndpoint.AddPayRecipient),
			("type", "till"), ("pay_recipient.till_name", "Shop"), ("pay_recipient.till_number", "456"));
		yield return Case("wallet recipient", "api/v1/pay_recipients", true,
			c => c.PayRecipientMobileWalletAsync(new PayRecipientMobileWalletRequest { Type = "mobile_wallet", PayRecipient = new MobileWalletPayRecipient { FirstName = "Ada", LastName = "Lovelace", PhoneNumber = "254700000001", Network = "M-PESA" } }, Token, KopokopoRequestEndpoint.AddPayRecipient),
			("type", "mobile_wallet"), ("pay_recipient.first_name", "Ada"), ("pay_recipient.last_name", "Lovelace"), ("pay_recipient.phone_number", "254700000001"), ("pay_recipient.network", "M-PESA"));
		yield return Case("paybill recipient", "api/v1/pay_recipients", true,
			c => c.PayRecipientPaybillAsync(new PayRecipientPaybillRequest { Type = "paybill", PayRecipient = new PaybillPayRecipient { PaybillName = "Utility", PaybillNumber = "111", PaybillAccountNumber = "222" } }, Token, KopokopoRequestEndpoint.AddPayRecipient),
			("type", "paybill"), ("pay_recipient.paybill_name", "Utility"), ("pay_recipient.paybill_number", "111"), ("pay_recipient.paybill_account_number", "222"));
		yield return Case("payment", "api/v1/payments", true,
			c => c.CreatePaymentAsync(new CreatePaymentRequest { DestinationType = "wallet", DestinationReference = "recipient-1", Description = "Invoice", Amount = new CreatePaymentAmount { Currency = "KES", Value = 250 }, Links = CallbackLinks() }, Token, KopokopoRequestEndpoint.CreatePayment),
			("destination_type", "wallet"), ("destination_reference", "recipient-1"), ("description", "Invoice"), ("amount.value", "250"), ("_links.callback_url", Callback));
		yield return Case("merchant bank", "api/v1/merchant_bank_accounts", true,
			c => c.CreateMerchantBankAccountAsync(new CreateMerchantBankAccountRequest { AccountName = "Ada", BankBranchRef = "branch", AccountNumber = "987", SettlementMethod = "RTS" }, Token, KopokopoRequestEndpoint.CreateMerchantBankAccount),
			("account_name", "Ada"), ("bank_branch_ref", "branch"), ("account_number", "987"), ("settlement_method", "RTS"));
		yield return Case("merchant wallet", "api/v1/merchant_wallets", true,
			c => c.CreateMerchantMobileWalletAsync(new CreateMerchantMobileWalletRequest { FirstName = "Ada", LastName = "Lovelace", PhoneNumber = "254700000001", Network = "M-PESA" }, Token, KopokopoRequestEndpoint.CreateMerchantMobileWallet),
			("first_name", "Ada"), ("last_name", "Lovelace"), ("phone_number", "254700000001"), ("network", "M-PESA"));
		yield return Case("blind transfer", "api/v1/settlement_transfers", true,
			c => c.CreateBlindTransferAsync(new CreateBlindTransferRequest { Amount = new BlindTransferAmount { Currency = "KES", Value = "100.50" }, Links = CallbackLinks() }, Token, KopokopoRequestEndpoint.CreateBlindTransfer),
			("amount.currency", "KES"), ("amount.value", "100.50"), ("_links.callback_url", Callback));
		yield return Case("targeted transfer", "api/v1/settlement_transfers", true,
			c => c.CreateTargetedTransferAsync(new CreateTargetedTransferRequest { Amount = new TargetedTransferAmount { Currency = "KES", Value = "100.50" }, DestinationType = "bank_account", DestinationReference = "account-1", Links = CallbackLinks() }, Token, KopokopoRequestEndpoint.CreateTargetedTransfer),
			("destination_type", "bank_account"), ("destination_reference", "account-1"), ("amount.value", "100.50"), ("_links.callback_url", Callback));
		yield return Case("polling", "api/v1/polling", true,
			c => c.PollTransactionsAsync(new PollTransactionRequest { Scope = "till", ScopeReference = "123", FromTime = new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero), ToTime = new DateTimeOffset(2024, 1, 2, 0, 0, 0, TimeSpan.Zero), Links = CallbackLinks() }, Token, KopokopoRequestEndpoint.Polling),
			("scope", "till"), ("scope_reference", "123"), ("from_time", "2024-01-01T00:00:00+00:00"), ("to_time", "2024-01-02T00:00:00+00:00"), ("_links.callback_url", Callback));
	}

	private static object[] Case(string name, string path, bool bearer, Func<KopokopoClient, Task<string>> invoke, params (string Path, string Value)[] fields) => new object[] { name, path, bearer, invoke, fields };

	[Theory]
	[MemberData(nameof(StringPostCases))]
	public async Task StringPostOperations_SendExpectedRequestAndPropagateApiError(string name, string path, bool bearer, Func<KopokopoClient, Task<string>> invoke, (string Path, string Value)[] fields)
	{
		Assert.False(string.IsNullOrWhiteSpace(name));
		using var handler = new RecordingHandler(HttpStatusCode.BadRequest, "{\"error_code\":123,\"error_message\":\"invalid request\"}");
		using var http = NewHttpClient(handler);
		var exception = await Assert.ThrowsAsync<KopokopoAPIException>(() => invoke(new KopokopoClient(http)));
		Assert.Equal(HttpStatusCode.BadRequest, exception.StatusCode);
		Assert.Equal(123, exception.KopokopoErrorResponse.ErrorCode);
		Assert.Equal("invalid request", exception.KopokopoErrorResponse.ErrorMessage);
		Assert.Equal("invalid request", exception.Message);
		AssertRequest(handler, path, bearer);
		using var json = JsonDocument.Parse(handler.Body!);
		foreach (var (field, value) in fields)
		{
			var element = json.RootElement;
			foreach (var part in field.Split('.')) element = element.GetProperty(part);
			Assert.Equal(value, element.ToString());
		}
	}

	[Fact]
	public async Task Sms_SendsExpectedBodyAndPropagatesApiError()
	{
		using var handler = new RecordingHandler(HttpStatusCode.BadRequest, "{\"error_code\":123,\"error_message\":\"invalid request\"}");
		using var http = NewHttpClient(handler);
		var request = new TransactionSMSNotificationRequest { WebhookEventReference = "event-1", Message = "Thank you", Links = CallbackLinks() };
		var error = await Assert.ThrowsAsync<KopokopoAPIException>(() => new KopokopoClient(http).TransactionSMSNotificationAsync(request, Token, KopokopoRequestEndpoint.TransactionSMSNotifications));
		Assert.Equal(HttpStatusCode.BadRequest, error.StatusCode);
		Assert.Equal(123, error.KopokopoErrorResponse.ErrorCode);
		Assert.Equal("invalid request", error.KopokopoErrorResponse.ErrorMessage);
		AssertRequest(handler, "api/v1/transaction_sms_notifications", null);
		using var json = JsonDocument.Parse(handler.Body!);
		Assert.Equal("event-1", json.RootElement.GetProperty("webhook_event_reference").GetString());
		Assert.Equal("Thank you", json.RootElement.GetProperty("message").GetString());
		Assert.Equal(Callback, json.RootElement.GetProperty("_links").GetProperty("callback_url").GetString());
	}

	private static MpesaPaymentRequest StkRequest() => new()
	{
		PaymentChannel = "M-PESA", TillNumber = "123",
		Subscriber = new Subscriber { FirstName = "Ada", PhoneNumber = "254700000001" },
		Amount = new MpesaPaymentAmount { Currency = "KES", Value = 125 }, Links = CallbackLinks()
	};

	private static async Task<string> ReceiveStk(KopokopoClient client, MpesaPaymentRequest request, bool asyncCall) => asyncCall
		? await client.ReceiveMpesaPaymentAsync(request, Token, KopokopoRequestEndpoint.ReceiveMpesaPaymentsViaStk)
		: client.ReceiveMpesaPayment(request, Token, KopokopoRequestEndpoint.ReceiveMpesaPaymentsViaStk);

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task Stk_EmptySuccessBodyReturnsLocationAndSendsExpectedRequest(bool asyncCall)
	{
		const string location = "https://service.example/api/v1/incoming_payments/payment-42";
		using var handler = new RecordingHandler(HttpStatusCode.Created, "", location);
		using var http = NewHttpClient(handler);
		var result = await ReceiveStk(new KopokopoClient(http), StkRequest(), asyncCall);
		Assert.Equal(location, result);
		AssertRequest(handler, "api/v1/incoming_payments", true);
		using var json = JsonDocument.Parse(handler.Body!);
		Assert.Equal("M-PESA", json.RootElement.GetProperty("payment_channel").GetString());
		Assert.Equal("123", json.RootElement.GetProperty("till_number").GetString());
		Assert.Equal("254700000001", json.RootElement.GetProperty("subscriber").GetProperty("phone_number").GetString());
		Assert.Equal("KES", json.RootElement.GetProperty("amount").GetProperty("currency").GetString());
		Assert.Equal(125, json.RootElement.GetProperty("amount").GetProperty("value").GetInt64());
		Assert.Equal(Callback, json.RootElement.GetProperty("_links").GetProperty("callback_url").GetString());
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task Stk_SuccessWithoutLocationFailsExplicitly(bool asyncCall)
	{
		using var handler = new RecordingHandler(HttpStatusCode.Created, "");
		using var http = NewHttpClient(handler);
		var error = await Assert.ThrowsAsync<InvalidOperationException>(() => ReceiveStk(new KopokopoClient(http), StkRequest(), asyncCall));
		Assert.Contains("Location", error.Message);
		AssertRequest(handler, "api/v1/incoming_payments", true);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task Stk_ApiErrorIsPreserved(bool asyncCall)
	{
		using var handler = new RecordingHandler(HttpStatusCode.BadRequest, "{\"error_code\":123,\"error_message\":\"invalid payment\"}");
		using var http = NewHttpClient(handler);
		var error = await Assert.ThrowsAsync<KopokopoAPIException>(() => ReceiveStk(new KopokopoClient(http), StkRequest(), asyncCall));
		Assert.Equal(HttpStatusCode.BadRequest, error.StatusCode);
		Assert.Equal(123, error.KopokopoErrorResponse.ErrorCode);
		Assert.Equal("invalid payment", error.Message);
		AssertRequest(handler, "api/v1/incoming_payments", true);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task Stk_InvalidRequestDoesNotSend(bool asyncCall)
	{
		using var handler = new RecordingHandler(HttpStatusCode.Created, "");
		using var http = NewHttpClient(handler);
		var request = StkRequest();
		request.TillNumber = "";
		var error = await Assert.ThrowsAsync<KopokopoAPIException>(() => ReceiveStk(new KopokopoClient(http), request, asyncCall));
		Assert.Equal(HttpStatusCode.BadRequest, error.StatusCode);
		Assert.Contains("Till Number", error.Message);
		Assert.Equal(0, handler.Count);
	}

	private static async Task<KopokopoSdk.Responses.KopokopoAccessTokenResponse> GetToken(KopokopoClient client, KopokopoApplicationAuthorizationRequest request, bool asyncCall) => asyncCall
		? await client.GetOAuthTokenAsync(request, KopokopoRequestEndpoint.OAuthToken)
		: client.GetOAuthToken(request, KopokopoRequestEndpoint.OAuthToken);

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task OAuthToken_PostsEncodedFormWithUserAgentAndDeserializesResponse(bool asyncCall)
	{
		using var handler = new RecordingHandler(HttpStatusCode.OK, "{\"access_token\":\"issued\",\"token_type\":\"bearer\",\"expires_in\":3600,\"created_at\":42}");
		using var http = NewHttpClient(handler);
		var result = await GetToken(new KopokopoClient(http), new KopokopoApplicationAuthorizationRequest { ClientId = "a+b &é", ClientSecret = "s=e&c/+ ?" }, asyncCall);
		AssertRequest(handler, "oauth/token", false, "application/x-www-form-urlencoded");
		Assert.Equal("client_id=a%2Bb+%26%C3%A9&client_secret=s%3De%26c%2F%2B+%3F&grant_type=client_credentials", handler.Body);
		Assert.Equal("KopokopoSdk/1.0", handler.UserAgent);
		Assert.Equal("issued", result.AccessToken);
		Assert.Equal("bearer", result.TokenType);
		Assert.Equal(3600, result.ExpiresIn);
		Assert.Equal(42, result.CreatedAt);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task OAuthToken_InvalidInputDoesNotSend(bool asyncCall)
	{
		using var handler = new RecordingHandler(HttpStatusCode.OK, "{}");
		using var http = NewHttpClient(handler);
		var request = new KopokopoApplicationAuthorizationRequest { ClientId = "", ClientSecret = "secret" };
		var error = await Assert.ThrowsAsync<KopokopoAPIException>(() => GetToken(new KopokopoClient(http), request, asyncCall));
		Assert.Equal(HttpStatusCode.BadRequest, error.StatusCode);
		Assert.Contains("Client Id", error.Message);
		Assert.Equal(0, handler.Count);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task OAuthToken_PropagatesApiError(bool asyncCall)
	{
		using var handler = new RecordingHandler(HttpStatusCode.Unauthorized, "{\"error_code\":401,\"error_message\":\"invalid credentials\"}");
		using var http = NewHttpClient(handler);
		var request = new KopokopoApplicationAuthorizationRequest { ClientId = "client", ClientSecret = "secret" };
		var error = await Assert.ThrowsAsync<KopokopoAPIException>(() => GetToken(new KopokopoClient(http), request, asyncCall));
		Assert.Equal(HttpStatusCode.Unauthorized, error.StatusCode);
		Assert.Equal(401, error.KopokopoErrorResponse.ErrorCode);
		Assert.Equal("invalid credentials", error.KopokopoErrorResponse.ErrorMessage);
		Assert.Equal("invalid credentials", error.Message);
		AssertRequest(handler, "oauth/token", false, "application/x-www-form-urlencoded");
		Assert.Equal("KopokopoSdk/1.0", handler.UserAgent);
	}

	[Fact]
	public async Task Introspection_PostsTokenAndDeserializesResponse()
	{
		using var handler = new RecordingHandler(HttpStatusCode.OK, "{\"active\":true,\"client_id\":\"client\",\"scope\":\"payments\",\"exp\":123}");
		using var http = NewHttpClient(handler);
		var result = await new KopokopoClient(http).GetTokenIntrospectionAsync(TokenRequest(), KopokopoRequestEndpoint.IntrospectOAuthToken);
		AssertRequest(handler, "oauth/introspect", false);
		using var json = JsonDocument.Parse(handler.Body!);
		Assert.Equal("client", json.RootElement.GetProperty("client_id").GetString());
		Assert.Equal("secret", json.RootElement.GetProperty("client_secret").GetString());
		Assert.Equal("token-to-revoke", json.RootElement.GetProperty("token").GetString());
		Assert.True(result.Active);
		Assert.Equal("client", result.ClientId);
		Assert.Equal("payments", result.Scope);
		Assert.Equal(123, result.Exp);
	}

	[Fact]
	public async Task Subscription_ReturnsLocation()
	{
		using var handler = new RecordingHandler(HttpStatusCode.Created, "", "https://service.example/subscriptions/42");
		using var http = NewHttpClient(handler);
		var result = await new KopokopoClient(http).CreateWebhookSubscriptionAsync(new WebhookSubscriptionRequest { EventType = "buygoods_transaction_received", Url = Callback, Scope = "till", ScopeReference = "123", EnableDarajaPayload = true }, Token, KopokopoRequestEndpoint.CreateWebHookSubscription);
		AssertRequest(handler, "api/v2/webhook_subscriptions", true);
		using var json = JsonDocument.Parse(handler.Body!);
		Assert.Equal("buygoods_transaction_received", json.RootElement.GetProperty("event_type").GetString());
		Assert.Equal(Callback, json.RootElement.GetProperty("url").GetString());
		Assert.Equal("till", json.RootElement.GetProperty("scope").GetString());
		Assert.Equal("123", json.RootElement.GetProperty("scope_reference").GetString());
		Assert.True(json.RootElement.GetProperty("enable_daraja_payload").GetBoolean());
		Assert.Equal("https://service.example/subscriptions/42", result);
	}

	public static IEnumerable<object[]> InvalidCases()
	{
		yield return Invalid("oauth", "Client Id", c => c.GetOAuthTokenAsync(new KopokopoApplicationAuthorizationRequest { ClientId = "", ClientSecret = "secret" }, KopokopoRequestEndpoint.OAuthToken));
		yield return Invalid("introspection", "Token", c => c.GetTokenIntrospectionAsync(new KopokopoAccessTokenRequest { ClientId = "client", ClientSecret = "secret", Token = "" }, KopokopoRequestEndpoint.IntrospectOAuthToken));
		yield return Invalid("revoke", "Token", c => c.RevokeOAuthTokenAsync(new KopokopoAccessTokenRequest { ClientId = "client", ClientSecret = "secret", Token = "" }, KopokopoRequestEndpoint.RevokeOAuthToken));
		yield return Invalid("subscription till", "Scope Reference", c => c.CreateWebhookSubscriptionAsync(new WebhookSubscriptionRequest { EventType = "event", Url = Callback, Scope = SubscriptionScope.ScopeTill, ScopeReference = "" }, Token, KopokopoRequestEndpoint.CreateWebHookSubscription));
		yield return Invalid("STK", "Subscriber", c => c.ReceiveMpesaPaymentAsync(new MpesaPaymentRequest { PaymentChannel = "M-PESA", TillNumber = "123", Subscriber = null!, Amount = new MpesaPaymentAmount(), Links = CallbackLinks() }, Token, KopokopoRequestEndpoint.ReceiveMpesaPaymentsViaStk));
		yield return Invalid("bank recipient", "Account Number", c => c.PayRecipientBankAccountAsync(new PayRecipientBankAccountRequest { Type = "bank", PayRecipient = new BankAccountPayRecipient { AccountName = "Ada", BankBranchRef = "branch", AccountNumber = "" } }, Token, KopokopoRequestEndpoint.AddPayRecipient));
		yield return Invalid("till recipient", "Till Number", c => c.PayRecipientExternalTillAsync(new PayRecipientExternalTillRequest { Type = "till", PayRecipient = new ExternalTillPayRecipient { TillName = "Shop", TillNumber = "" } }, Token, KopokopoRequestEndpoint.AddPayRecipient));
		yield return Invalid("wallet recipient", "Phone Number", c => c.PayRecipientMobileWalletAsync(new PayRecipientMobileWalletRequest { Type = "wallet", PayRecipient = new MobileWalletPayRecipient { FirstName = "Ada", LastName = "Lovelace", PhoneNumber = "", Network = "M-PESA" } }, Token, KopokopoRequestEndpoint.AddPayRecipient));
		yield return Invalid("paybill recipient", "Paybill Account Number", c => c.PayRecipientPaybillAsync(new PayRecipientPaybillRequest { Type = "paybill", PayRecipient = new PaybillPayRecipient { PaybillName = "Utility", PaybillNumber = "111", PaybillAccountNumber = "" } }, Token, KopokopoRequestEndpoint.AddPayRecipient));
		yield return Invalid("payment", "Destination Reference", c => c.CreatePaymentAsync(new CreatePaymentRequest { DestinationType = "wallet", DestinationReference = "", Description = "invoice", Amount = new CreatePaymentAmount(), Links = CallbackLinks() }, Token, KopokopoRequestEndpoint.CreatePayment));
		yield return Invalid("merchant bank", "Account Number", c => c.CreateMerchantBankAccountAsync(new CreateMerchantBankAccountRequest { AccountName = "Ada", BankBranchRef = "branch", AccountNumber = "", SettlementMethod = "RTS" }, Token, KopokopoRequestEndpoint.CreateMerchantBankAccount));
		yield return Invalid("merchant wallet", "Phone Number", c => c.CreateMerchantMobileWalletAsync(new CreateMerchantMobileWalletRequest { FirstName = "Ada", LastName = "Lovelace", PhoneNumber = "", Network = "M-PESA" }, Token, KopokopoRequestEndpoint.CreateMerchantMobileWallet));
		yield return Invalid("blind transfer", "Links", c => c.CreateBlindTransferAsync(new CreateBlindTransferRequest { Links = null! }, Token, KopokopoRequestEndpoint.CreateBlindTransfer));
		yield return Invalid("targeted transfer", "Destination Reference", c => c.CreateTargetedTransferAsync(new CreateTargetedTransferRequest { Amount = new TargetedTransferAmount(), DestinationType = "bank", DestinationReference = "", Links = CallbackLinks() }, Token, KopokopoRequestEndpoint.CreateTargetedTransfer));
		yield return Invalid("polling", "Scope Reference", c => c.PollTransactionsAsync(new PollTransactionRequest { Scope = "company", ScopeReference = "", FromTime = new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero), ToTime = new DateTimeOffset(2024, 1, 2, 0, 0, 0, TimeSpan.Zero), Links = CallbackLinks() }, Token, KopokopoRequestEndpoint.Polling));
		yield return Invalid("SMS", "Message", c => c.TransactionSMSNotificationAsync(new TransactionSMSNotificationRequest { WebhookEventReference = "event", Message = "", Links = CallbackLinks() }, Token, KopokopoRequestEndpoint.TransactionSMSNotifications));
	}

	private static object[] Invalid(string name, string message, Func<KopokopoClient, Task> invoke) => new object[] { name, message, invoke };

	[Theory]
	[MemberData(nameof(InvalidCases))]
	public async Task InvalidRequests_ReturnBadRequestWithoutSending(string name, string message, Func<KopokopoClient, Task> invoke)
	{
		Assert.False(string.IsNullOrWhiteSpace(name));
		using var handler = new RecordingHandler(HttpStatusCode.OK, "{}");
		using var http = NewHttpClient(handler);
		var exception = await Assert.ThrowsAsync<KopokopoAPIException>(() => invoke(new KopokopoClient(http)));
		Assert.Equal(HttpStatusCode.BadRequest, exception.StatusCode);
		Assert.Contains(message, exception.Message);
		Assert.Equal(0, handler.Count);
	}

	[Fact]
	public async Task PostError_DeserializesApiErrorWithoutRetryingBadRequest()
	{
		using var handler = new RecordingHandler(HttpStatusCode.BadRequest, "{\"error_code\":123,\"error_message\":\"invalid payment\"}");
		using var http = NewHttpClient(handler);
		var request = new CreateBlindTransferRequest { Links = CallbackLinks() };
		var error = await Assert.ThrowsAsync<KopokopoAPIException>(() => new KopokopoClient(http).CreateBlindTransferAsync(request, Token, KopokopoRequestEndpoint.CreateBlindTransfer));
		AssertRequest(handler, "api/v1/settlement_transfers", true);
		Assert.Equal(HttpStatusCode.BadRequest, error.StatusCode);
		Assert.Equal(123, error.KopokopoErrorResponse.ErrorCode);
		Assert.Equal("invalid payment", error.Message);
		Assert.Equal("invalid payment", error.KopokopoErrorResponse.ErrorMessage);
	}

	[Fact]
	public async Task CompanySubscription_AllowsMissingScopeReference()
	{
		using var handler = new RecordingHandler(HttpStatusCode.Created, "", "https://service.example/subscriptions/42");
		using var http = NewHttpClient(handler);
		var result = await new KopokopoClient(http).CreateWebhookSubscriptionAsync(new WebhookSubscriptionRequest { EventType = "event", Url = Callback, Scope = "company" }, Token, KopokopoRequestEndpoint.CreateWebHookSubscription);
		Assert.Equal("https://service.example/subscriptions/42", result);
		AssertRequest(handler, "api/v2/webhook_subscriptions", true);
		using var json = JsonDocument.Parse(handler.Body!);
		Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("scope_reference").ValueKind);
	}

	private static HttpClient NewHttpClient(HttpMessageHandler handler) => new(handler) { BaseAddress = new Uri("https://service.example/") };

	private static void AssertRequest(RecordingHandler handler, string path, bool? bearer, string contentType = "application/json")
	{
		Assert.Equal(1, handler.Count);
		Assert.Equal(HttpMethod.Post, handler.Method);
		Assert.Equal(new Uri("https://service.example/" + path), handler.Uri);
		Assert.Equal(contentType, handler.ContentType);
		if (bearer.HasValue)
		{
			Assert.Equal(bearer.Value ? "Bearer" : null, handler.Authorization?.Scheme);
			Assert.Equal(bearer.Value ? Token : null, handler.Authorization?.Parameter);
		}
	}

	private sealed class RecordingHandler(HttpStatusCode status, string body, string? location = null) : HttpMessageHandler
	{
		public int Count { get; private set; }
		public HttpMethod? Method { get; private set; }
		public Uri? Uri { get; private set; }
		public AuthenticationHeaderValue? Authorization { get; private set; }
		public string? ContentType { get; private set; }
		public string? UserAgent { get; private set; }
		public string? Body { get; private set; }

		protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			Count++;
			Method = request.Method;
			Uri = request.RequestUri;
			Authorization = request.Headers.Authorization;
			ContentType = request.Content?.Headers.ContentType?.MediaType;
			UserAgent = request.Headers.UserAgent.ToString();
			Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
			var response = new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
			if (location is not null) response.Headers.Location = new Uri(location);
			return response;
		}
	}
}
