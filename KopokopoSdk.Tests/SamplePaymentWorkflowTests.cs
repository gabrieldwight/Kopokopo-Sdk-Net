using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Text;
using System.Text.Json;
using KopokopoSdk;
using KopokopoSdk.Web.Controllers;
using KopokopoSdk.Web.Models;
using KopokopoSdk.Web.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace KopokopoSdk.Tests;

public class SamplePaymentWorkflowTests
{
	private const string Id = "12345678-1234-1234-1234-123456789abc";
	private const string Location = "https://sandbox.kopokopo.com/api/v2/incoming_payments/" + Id;

	[Fact]
	public async Task Initiation_sends_one_v2_payment_with_bearer_and_redirects_to_id()
	{
		using var fixture = new Fixture();
		fixture.PaymentResponse = () => Response(HttpStatusCode.Created, location: Location);

		var result = Assert.IsType<RedirectToActionResult>(await fixture.Controller.MpesaPayment(ValidPayment()));

		Assert.Equal(nameof(HomeController.MpesaPaymentStatus), result.ActionName);
		Assert.Equal(Id, result.RouteValues!["id"]!.ToString());
		Assert.Contains("does not mean payment succeeded", fixture.Controller.TempData["PaymentAccepted"]!.ToString());
		var payment = Assert.Single(fixture.PaymentHandler.Requests);
		Assert.Equal(HttpMethod.Post, payment.Method);
		Assert.Equal("https://sandbox.kopokopo.com/api/v2/incoming_payments", payment.Uri);
		Assert.Equal("Bearer test-token", payment.Authorization);
		using var json = JsonDocument.Parse(payment.Body!);
		var root = json.RootElement;
		Assert.Equal("M-PESA STK Push", root.GetProperty("payment_channel").GetString());
		Assert.Equal("K123456", root.GetProperty("till_number").GetString());
		Assert.Equal("+254999999999", root.GetProperty("subscriber").GetProperty("phone_number").GetString());
		Assert.Equal("KES", root.GetProperty("amount").GetProperty("currency").GetString());
		Assert.Equal(100, root.GetProperty("amount").GetProperty("value").GetInt32());
		Assert.Equal("https://example.test/callback", root.GetProperty("_links").GetProperty("callback_url").GetString());
		var oauth = Assert.Single(fixture.SdkHandler.Requests);
		Assert.Equal("https://sandbox.kopokopo.com/oauth/token", oauth.Uri);
	}

	[Theory]
	[InlineData(null)]
	[InlineData("https://api.kopokopo.com/api/v2/incoming_payments/12345678-1234-1234-1234-123456789abc")]
	[InlineData("https://sandbox.kopokopo.com/api/v1/incoming_payments/12345678-1234-1234-1234-123456789abc")]
	[InlineData("https://sandbox.kopokopo.com/api/v2/incoming_payments/12345678-1234-1234-1234-123456789abc?x=1")]
	public async Task Invalid_location_is_not_followed_or_treated_as_success(string? location)
	{
		using var fixture = new Fixture();
		fixture.PaymentResponse = () => Response(HttpStatusCode.Created, location: location);

		Assert.IsType<ViewResult>(await fixture.Controller.MpesaPayment(ValidPayment()));

		Assert.Contains(fixture.Controller.ModelState[string.Empty]!.Errors, e => e.ErrorMessage.Contains("did not return a valid payment location"));
		Assert.Single(fixture.PaymentHandler.Requests);
		Assert.Single(fixture.SdkHandler.Requests);
	}

	[Fact]
	public async Task Payment_http_failure_is_visible_and_not_retried()
	{
		using var fixture = new Fixture();
		fixture.PaymentResponse = () => Response(HttpStatusCode.ServiceUnavailable, "sandbox unavailable");

		Assert.IsType<ViewResult>(await fixture.Controller.MpesaPayment(ValidPayment()));

		Assert.Contains(fixture.Controller.ModelState[string.Empty]!.Errors, e => e.ErrorMessage.Contains("503") && e.ErrorMessage.Contains("sandbox unavailable"));
		Assert.Single(fixture.PaymentHandler.Requests);
	}

	[Fact]
	public async Task Status_queries_v2_and_returns_result_and_reuses_token()
	{
		using var fixture = new Fixture();
		fixture.StatusResponse = () => Response(HttpStatusCode.OK, "{\"data\":{\"id\":\"" + Id + "\",\"attributes\":{\"status\":\"Failed\",\"event\":{\"errors\":[\"Declined\"]}}}}");

		var first = Assert.IsType<ViewResult>(await fixture.Controller.MpesaPaymentStatus(Id));
		var model = Assert.IsType<PaymentStatusViewModel>(first.Model);
		Assert.Equal("Failed", model.Result!.Data.Attributes.Status);
		Assert.Contains("Declined", model.Result.Data.Attributes.Event.Errors.ToString());
		await fixture.Controller.MpesaPaymentStatus(Id);

		Assert.Equal(3, fixture.SdkHandler.Requests.Count);
		Assert.Equal("https://sandbox.kopokopo.com/api/v2/incoming_payments/" + Id, fixture.SdkHandler.Requests[1].Uri);
		Assert.Equal(HttpMethod.Get, fixture.SdkHandler.Requests[1].Method);
		Assert.Equal("Bearer test-token", fixture.SdkHandler.Requests[1].Authorization);
		Assert.Equal(fixture.SdkHandler.Requests[1].Uri, fixture.SdkHandler.Requests[2].Uri);
		Assert.Empty(fixture.PaymentHandler.Requests);
	}

	[Fact]
	public async Task Status_api_errors_are_visible()
	{
		using var fixture = new Fixture();
		fixture.StatusResponse = () => Response(HttpStatusCode.NotFound, "{\"error_code\":404,\"error_message\":\"Not found\"}");

		Assert.IsType<ViewResult>(await fixture.Controller.MpesaPaymentStatus(Id));

		Assert.Contains(fixture.Controller.ModelState[string.Empty]!.Errors, e => e.ErrorMessage.Contains("404") && e.ErrorMessage.Contains("Not found"));
		Assert.Equal(2, fixture.SdkHandler.Requests.Count);
	}

	[Fact]
	public async Task Incomplete_status_response_is_not_reported_as_success()
	{
		using var fixture = new Fixture();
		Assert.IsType<ViewResult>(await fixture.Controller.MpesaPaymentStatus(Id));
		Assert.Contains(fixture.Controller.ModelState[string.Empty]!.Errors, e => e.ErrorMessage.Contains("incomplete payment response"));
	}

	[Fact]
	public async Task Token_api_error_is_visible_and_payment_is_not_submitted()
	{
		using var fixture = new Fixture();
		fixture.TokenResponse = () => Response(HttpStatusCode.Unauthorized, "{\"error_code\":401,\"error_message\":\"Invalid credentials\"}");
		Assert.IsType<ViewResult>(await fixture.Controller.MpesaPayment(ValidPayment()));
		Assert.Contains(fixture.Controller.ModelState[string.Empty]!.Errors, e => e.ErrorMessage.Contains("401") && e.ErrorMessage.Contains("Invalid credentials"));
		Assert.Single(fixture.SdkHandler.Requests);
		Assert.Empty(fixture.PaymentHandler.Requests);
	}

	[Fact]
	public async Task Short_lived_token_is_not_cached()
	{
		using var fixture = new Fixture();
		fixture.TokenResponse = () => Response(HttpStatusCode.OK, "{\"access_token\":\"test-token\",\"expires_in\":60}");
		await fixture.Controller.MpesaPaymentStatus(Id);
		await fixture.Controller.MpesaPaymentStatus(Id);
		Assert.Equal(2, fixture.SdkHandler.Requests.Count(r => r.Uri.EndsWith("/oauth/token")));
		Assert.Equal(2, fixture.SdkHandler.Requests.Count(r => r.Uri.EndsWith("/" + Id)));
	}

	[Theory]
	[InlineData("https://evil.example/12345678-1234-1234-1234-123456789abc")]
	[InlineData("not-a-uuid")]
	public async Task Invalid_status_id_never_reaches_network(string id)
	{
		using var fixture = new Fixture();
		Assert.IsType<ViewResult>(await fixture.Controller.MpesaPaymentStatus(id));
		Assert.False(fixture.Controller.ModelState.IsValid);
		Assert.Empty(fixture.SdkHandler.Requests);
		Assert.Empty(fixture.PaymentHandler.Requests);
	}

	[Fact]
	public async Task Non_loopback_requests_are_forbidden_without_network_calls()
	{
		using var fixture = new Fixture();
		fixture.Controller.HttpContext.Connection.RemoteIpAddress = IPAddress.Parse("192.0.2.1");
		Assert.Equal(403, Assert.IsType<StatusCodeResult>(fixture.Controller.MpesaPayment()).StatusCode);
		Assert.Equal(403, Assert.IsType<StatusCodeResult>(await fixture.Controller.MpesaPayment(ValidPayment())).StatusCode);
		Assert.Equal(403, Assert.IsType<StatusCodeResult>(await fixture.Controller.MpesaPaymentStatus(Id)).StatusCode);
		Assert.Empty(fixture.SdkHandler.Requests);
		Assert.Empty(fixture.PaymentHandler.Requests);
	}

	[Fact]
	public async Task Invalid_model_state_is_not_submitted()
	{
		using var fixture = new Fixture();
		fixture.Controller.ModelState.AddModelError("Amount", "invalid");
		Assert.IsType<ViewResult>(await fixture.Controller.MpesaPayment(ValidPayment()));
		Assert.Empty(fixture.SdkHandler.Requests);
		Assert.Empty(fixture.PaymentHandler.Requests);
	}

	[Fact]
	public void Payment_validation_requires_test_phone_positive_amount_and_secure_callback()
	{
		var payment = ValidPayment();
		payment.PhoneNumber = "0712345678";
		payment.Amount = 0;
		payment.CallbackUrl = "http://example.test/callback";
		var errors = new List<ValidationResult>();
		Assert.False(Validator.TryValidateObject(payment, new ValidationContext(payment), errors, validateAllProperties: true));
		Assert.Contains(errors, error => error.MemberNames.Contains(nameof(payment.PhoneNumber)));
		Assert.Contains(errors, error => error.MemberNames.Contains(nameof(payment.Amount)));
		Assert.Contains(errors, error => error.MemberNames.Contains(nameof(payment.CallbackUrl)));
		var valid = ValidPayment();
		Assert.True(Validator.TryValidateObject(valid, new ValidationContext(valid), new List<ValidationResult>(), true));
		valid.CallbackUrl = "https://user:password@example.test/callback";
		errors.Clear();
		Assert.False(Validator.TryValidateObject(valid, new ValidationContext(valid), errors, true));
		Assert.Contains(errors, error => error.MemberNames.Contains(nameof(valid.CallbackUrl)));
	}

	[Fact]
	public void Payment_submission_requires_antiforgery_validation()
	{
		var method = typeof(HomeController).GetMethod(nameof(HomeController.MpesaPayment), new[] { typeof(StkPushViewModel) });
		Assert.NotNull(method);
		Assert.NotNull(Attribute.GetCustomAttribute(method, typeof(ValidateAntiForgeryTokenAttribute)));
		Assert.NotNull(Attribute.GetCustomAttribute(method, typeof(HttpPostAttribute)));
	}

	private static StkPushViewModel ValidPayment() => new()
	{
		TillNumber = "K123456", FirstName = "Test", LastName = "Buyer", PhoneNumber = "+254999999999",
		Amount = 100, CallbackUrl = "https://example.test/callback"
	};

	private static HttpResponseMessage Response(HttpStatusCode status, string body = "", string? location = null)
	{
		var response = new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
		if (location != null) response.Headers.Location = new Uri(location);
		return response;
	}

	private sealed record CapturedRequest(HttpMethod Method, string Uri, string? Authorization, string? Body);

	private sealed class RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
	{
		public List<CapturedRequest> Requests { get; } = new();
		protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			Requests.Add(new(request.Method, request.RequestUri!.ToString(), request.Headers.Authorization?.ToString(),
				request.Content == null ? null : await request.Content.ReadAsStringAsync(cancellationToken)));
			return respond(request);
		}
	}

	private sealed class ClientFactory(HttpClient client) : IHttpClientFactory
	{
		public HttpClient CreateClient(string name)
		{
			Assert.Equal("SandboxPayments", name);
			return client;
		}
	}

	private sealed class Fixture : IDisposable
	{
		public RecordingHandler SdkHandler { get; }
		public RecordingHandler PaymentHandler { get; }
		public Func<HttpResponseMessage> PaymentResponse { get; set; } = () => Response(HttpStatusCode.Created, location: Location);
		public Func<HttpResponseMessage> StatusResponse { get; set; } = () => Response(HttpStatusCode.OK, "{}");
		public Func<HttpResponseMessage> TokenResponse { get; set; } = () => Response(HttpStatusCode.OK, "{\"access_token\":\"test-token\",\"expires_in\":3600}");
		public HomeController Controller { get; }
		private readonly HttpClient _sdkClient;
		private readonly HttpClient _paymentClient;
		private readonly MemoryCache _cache = new(new MemoryCacheOptions());

		public Fixture()
		{
			SdkHandler = new RecordingHandler(request => request.RequestUri!.AbsolutePath == "/oauth/token"
				? TokenResponse() : StatusResponse());
			PaymentHandler = new RecordingHandler(_ => PaymentResponse());
			_sdkClient = new HttpClient(SdkHandler) { BaseAddress = new Uri("https://sandbox.kopokopo.com/") };
			_paymentClient = new HttpClient(PaymentHandler) { BaseAddress = new Uri("https://sandbox.kopokopo.com/") };
			var context = new DefaultHttpContext();
			context.Connection.RemoteIpAddress = IPAddress.Loopback;
			Controller = new HomeController(Options.Create(new KopokopoApiConfiguration { ClientId = "client", ClientSecret = "secret", ApiKey = "test" }),
				new KopokopoClient(_sdkClient), _cache, NullLogger<HomeController>.Instance, new ClientFactory(_paymentClient))
			{
				ControllerContext = new ControllerContext { HttpContext = context },
				TempData = new TempDataDictionary(context, new EmptyTempDataProvider())
			};
		}
		public void Dispose() { _sdkClient.Dispose(); _paymentClient.Dispose(); _cache.Dispose(); }
	}

	private sealed class EmptyTempDataProvider : ITempDataProvider
	{
		public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
		public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
	}
}
