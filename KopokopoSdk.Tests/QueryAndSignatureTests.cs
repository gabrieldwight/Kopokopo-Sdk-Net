using System.Net;
using System.Security.Cryptography;
using System.Text;
using KopokopoSdk;
using KopokopoSdk.Exceptions;
using KopokopoSdk.Requests;
using KopokopoSdk.Util;
using Xunit;

namespace KopokopoSdk.Tests;

public class QueryAndSignatureTests
{
	[Theory]
	[InlineData("mpesa", "api/v1/incoming_payments/")]
	[InlineData("payment", "api/v1/payments/")]
	[InlineData("poll", "api/v1/polling/")]
	[InlineData("transfer", "api/v1/settlement_transfers/")]
	[InlineData("sms", "api/v1/transaction_sms_notifications/")]
	public async Task Queries_send_bearer_token_and_deserialize_status(string operation, string endpoint)
	{
		using var handler = new QueryHandler(HttpStatusCode.OK, "{\"data\":{\"id\":\"ref-123\",\"attributes\":{\"status\":\"Success\"}}}");
		using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://sandbox.example/") };
		var client = new KopokopoClient(httpClient);

		var (id, status) = await Query(client, operation, endpoint, "ref-123");

		Assert.Equal("ref-123", id);
		Assert.Equal("Success", status);
		Assert.Equal(HttpMethod.Get, handler.Method);
		Assert.Equal("/" + endpoint + "ref-123", handler.Path);
		Assert.Equal("Bearer", handler.Scheme);
		Assert.Equal("token", handler.Token);
		Assert.Equal(1, handler.Calls);
	}

	[Theory]
	[InlineData("mpesa")]
	[InlineData("payment")]
	[InlineData("poll")]
	[InlineData("transfer")]
	[InlineData("sms")]
	public async Task Queries_reject_empty_id_before_sending(string operation)
	{
		using var handler = new QueryHandler(HttpStatusCode.OK, "{}");
		using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://sandbox.example/") };
		var client = new KopokopoClient(httpClient);

		var exception = await Assert.ThrowsAsync<KopokopoAPIException>(() => Query(client, operation, "api/", " "));

		Assert.Equal(HttpStatusCode.BadRequest, exception.StatusCode);
		Assert.Equal(0, handler.Calls);
	}

	[Fact]
	public async Task Token_information_uses_bearer_and_reads_response()
	{
		using var handler = new QueryHandler(HttpStatusCode.OK, "{\"expires_in\":3600,\"application\":{\"uid\":\"app-1\"}}");
		using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://sandbox.example/") };
		var client = new KopokopoClient(httpClient);

		var result = await client.GetTokenInformationAsync("token", KopokopoRequestEndpoint.TokenInformation);

		Assert.Equal(3600, result.ExpiresIn);
		Assert.Equal("app-1", result.Application.Uid);
		Assert.Equal("/oauth/token/info", handler.Path);
		Assert.Equal("token", handler.Token);
	}

	[Fact]
	public async Task Token_information_rejects_empty_token_without_sending()
	{
		using var handler = new QueryHandler(HttpStatusCode.OK, "{}");
		using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://sandbox.example/") };
		var client = new KopokopoClient(httpClient);

		var exception = await Assert.ThrowsAsync<KopokopoAPIException>(() => client.GetTokenInformationAsync(" ", "oauth/token/info"));

		Assert.Equal(HttpStatusCode.BadRequest, exception.StatusCode);
		Assert.Equal(0, handler.Calls);
	}

	[Fact]
	public async Task Cancelled_query_does_not_send_a_request()
	{
		using var handler = new QueryHandler(HttpStatusCode.OK, "{}");
		using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://sandbox.example/") };
		var client = new KopokopoClient(httpClient);
		using var cancellation = new CancellationTokenSource();
		cancellation.Cancel();

		await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.GetTokenInformationAsync("token", "oauth/token/info", cancellation.Token));
		Assert.Equal(0, handler.Calls);
	}

	[Fact]
	public async Task Api_error_preserves_status_and_error_details()
	{
		using var handler = new QueryHandler(HttpStatusCode.Unauthorized, "{\"error_code\":401,\"error_message\":\"Invalid token\"}");
		using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://sandbox.example/") };
		var client = new KopokopoClient(httpClient);

		var exception = await Assert.ThrowsAsync<KopokopoAPIException>(() => client.GetTokenInformationAsync("bad-token", "oauth/token/info"));

		Assert.Equal(HttpStatusCode.Unauthorized, exception.StatusCode);
		Assert.Equal(401, exception.KopokopoErrorResponse.ErrorCode);
		Assert.Equal("Invalid token", exception.Message);
		Assert.Equal(1, handler.Calls);
	}

	[Fact]
	public void Signature_matches_known_hmac_sha256_vector_and_rejects_tampering()
	{
		const string body = "The quick brown fox jumps over the lazy dog";
		const string signature = "f7bc83f430538424b13298e6aa6fb143ef4d59a14946175997479dbc2d1a3cd8";

		Assert.True(WebhookSignatureUtil.ValidateKopokopoSignature(body, "key", signature));
		Assert.False(WebhookSignatureUtil.ValidateKopokopoSignature(body + "!", "key", signature));
		Assert.False(WebhookSignatureUtil.ValidateKopokopoSignature(body, "wrong", signature));
	}

	[Fact]
	public void Signature_uses_utf8_for_non_ascii_payloads()
	{
		const string body = "{\"name\":\"Jos\u00e9\"}";
		using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes("key"));
		var signature = Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(body))).ToLowerInvariant();

		Assert.True(WebhookSignatureUtil.ValidateKopokopoSignature(body, "key", signature));
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData(" ")]
	public void Missing_signature_is_rejected(string? signature)
	{
		Assert.Throws<ArgumentNullException>(() => WebhookSignatureUtil.ValidateKopokopoSignature("{}", "key", signature!));
	}

	private static async Task<(string Id, string Status)> Query(KopokopoClient client, string operation, string endpoint, string id)
	{
		switch (operation)
		{
			case "mpesa":
				var mpesa = await client.QueryMpesaPaymentAsync(new MpesaPaymentStatusRequest { Id = id }, "token", endpoint);
				return (mpesa.Data.Id, mpesa.Data.Attributes.Status);
			case "payment":
				var payment = await client.QueryPaymentStatusAsync(new CreatePaymentStatusRequest { Id = id }, "token", endpoint);
				return (payment.Data.Id, payment.Data.Attributes.Status);
			case "poll":
				var poll = await client.QueryPollTransactionStatusAsync(new PollTransactionStatusRequest { Id = id }, "token", endpoint);
				return (poll.Data.Id, poll.Data.Attributes.Status);
			case "transfer":
				var transfer = await client.QueryTransferStatusAsync(new SettlementTransferQueryRequest { Id = id }, "token", endpoint);
				return (transfer.Data.Id, transfer.Data.Attributes.Status);
			case "sms":
				var sms = await client.QueryTransactionSMSNotificationStatusAsync(new TransactionSMSNotificationQueryStatusRequest { Id = id }, "token", endpoint);
				return (sms.Data.Id, sms.Data.Attributes.Status);
			default:
				throw new ArgumentOutOfRangeException(nameof(operation));
		}
	}

	private sealed class QueryHandler(HttpStatusCode status, string body) : HttpMessageHandler
	{
		public int Calls { get; private set; }
		public HttpMethod? Method { get; private set; }
		public string? Path { get; private set; }
		public string? Scheme { get; private set; }
		public string? Token { get; private set; }

		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			Calls++;
			Method = request.Method;
			Path = request.RequestUri!.AbsolutePath;
			Scheme = request.Headers.Authorization?.Scheme;
			Token = request.Headers.Authorization?.Parameter;
			return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
		}
	}
}