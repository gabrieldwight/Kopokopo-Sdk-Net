using KopokopoSdk.Exceptions;
using KopokopoSdk.Interfaces;
using KopokopoSdk.Requests;
using KopokopoSdk.Web.Models;
using KopokopoSdk.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace KopokopoSdk.Web.Controllers
{
    public class HomeController : Controller
    {
        private readonly KopokopoApiConfiguration _kopokopoApiConfiguration;
        private readonly IKopokopoClient _kopokopoClient;
        private readonly IMemoryCache _memoryCache;
        private readonly ILogger<HomeController> _logger;
        private readonly IHttpClientFactory _httpClientFactory;

        public HomeController(IOptions<KopokopoApiConfiguration> kopokopoApiConfiguration, IKopokopoClient kopokopoClient, 
            IMemoryCache memoryCache, ILogger<HomeController> logger, IHttpClientFactory httpClientFactory)
        {
            _kopokopoApiConfiguration = kopokopoApiConfiguration.Value;
            _kopokopoClient = kopokopoClient;
            _memoryCache = memoryCache;
            _logger = logger;
            _httpClientFactory = httpClientFactory;
        }

        public IActionResult Index()
        {
            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        public IActionResult WebhookSubscription()
        {
            WebSubcriptionViewModel webSubcriptionViewModel = new WebSubcriptionViewModel();
            webSubcriptionViewModel.WebhookEventType = new List<SelectListItem>()
            {
                new SelectListItem() { Text = "Buy Goods Transaction Received", Value = SubscriptionEventType.BuyGoodsTransactionReceived },
                new SelectListItem() { Text = "Buy Goods Transaction Reversed",  Value = SubscriptionEventType.BuyGoodsTransactionReversed },
                new SelectListItem() { Text = "B2B Transaction Received", Value = SubscriptionEventType.B2BTransactionReceived },
                new SelectListItem() { Text = "B2B Transaction Reversed", Value = SubscriptionEventType.B2BTransactionReversed },
                new SelectListItem() { Text = "M2M Transaction Received", Value = SubscriptionEventType.M2MTransactionReceived },
                new SelectListItem() { Text = "Settlement Transfer Completed", Value = SubscriptionEventType.SettlementTransferCompleted },
                new SelectListItem() { Text = "Customer Created", Value = SubscriptionEventType.CustomerCreated },
                new SelectListItem() { Text = "Card Transaction Received", Value = SubscriptionEventType.CardTransactionReceived },
                new SelectListItem() { Text = "Card Transaction Voided", Value = SubscriptionEventType.CardTransactionVoided },
                new SelectListItem() { Text = "Card Transaction Reversed", Value = SubscriptionEventType.CardTransactionReversed }
            };

            webSubcriptionViewModel.WebhookScope = new List<SelectListItem>()
            {
                new SelectListItem() { Text = "Company", Value = SubscriptionScope.ScopeCompany },
                new SelectListItem() { Text = "TIll", Value = SubscriptionScope.ScopeTill}
            };

            return View(webSubcriptionViewModel);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> WebhookSubscription(WebSubcriptionViewModel webSubcriptionViewModel)
        {
            try
            {
                WebhookSubscriptionRequest webhookSubscriptionRequest = new WebhookSubscriptionRequest();
                webhookSubscriptionRequest.EventType = webSubcriptionViewModel.SelectedEventType;
                webhookSubscriptionRequest.Url = webSubcriptionViewModel.WebhookUrl;
                webhookSubscriptionRequest.Scope = webSubcriptionViewModel.SelectedScope;
                webhookSubscriptionRequest.ScopeReference = webSubcriptionViewModel.WebhookScopeReference;

                var results = await _kopokopoClient.CreateWebhookSubscriptionAsync(webhookSubscriptionRequest, await RetrieveAccessToken(), KopokopoRequestEndpoint.CreateWebHookSubscription);

                return RedirectToAction(nameof(Index));
            }
            catch (KopokopoAPIException ex)
            {
                _logger.LogError(ex, ex.Message);
            }
            return RedirectToAction(nameof(WebhookSubscription));
        }

        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public IActionResult MpesaPayment()
        {
            if (!IsLocalRequest()) return StatusCode(StatusCodes.Status403Forbidden);
            return View(new StkPushViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MpesaPayment(StkPushViewModel stkPushViewModel)
        {
            if (!IsLocalRequest()) return StatusCode(StatusCodes.Status403Forbidden);
            if (!ModelState.IsValid) return View(stkPushViewModel);
            try
            {
                MpesaPaymentRequest mpesaPaymentRequest = new MpesaPaymentRequest();
                mpesaPaymentRequest.PaymentChannel = "M-PESA STK Push";
                mpesaPaymentRequest.TillNumber = stkPushViewModel.TillNumber;
                mpesaPaymentRequest.Subscriber = new Subscriber();
                mpesaPaymentRequest.Subscriber.FirstName = stkPushViewModel.FirstName;
                mpesaPaymentRequest.Subscriber.LastName = stkPushViewModel.LastName;
                mpesaPaymentRequest.Subscriber.PhoneNumber = stkPushViewModel.PhoneNumber;
                mpesaPaymentRequest.Subscriber.Email = stkPushViewModel.Email!;
                mpesaPaymentRequest.Amount = new MpesaPaymentAmount();
                mpesaPaymentRequest.Amount.Currency = stkPushViewModel.Currency;
                mpesaPaymentRequest.Amount.Value = stkPushViewModel.Amount;
                mpesaPaymentRequest.Links = new Links();
                mpesaPaymentRequest.Links.CallbackUrl = stkPushViewModel.CallbackUrl;

                // Submit once: automatic retries of a payment POST can create duplicates.
                using var request = new HttpRequestMessage(HttpMethod.Post, "api/v2/incoming_payments");
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await RetrieveAccessToken());
                request.Headers.Accept.ParseAdd("application/json");
                request.Content = JsonContent.Create(mpesaPaymentRequest);
                using var response = await _httpClientFactory.CreateClient("SandboxPayments").SendAsync(request, HttpContext.RequestAborted);
                if (!response.IsSuccessStatusCode)
                {
                    var detail = await response.Content.ReadAsStringAsync(HttpContext.RequestAborted);
                    ModelState.AddModelError(string.Empty, $"Sandbox returned HTTP {(int)response.StatusCode}: {LimitError(detail)}");
                    return View(stkPushViewModel);
                }

                var location = response.Headers.Location;
                if (location == null || !location.IsAbsoluteUri || location.Scheme != Uri.UriSchemeHttps ||
                    !string.Equals(location.Host, "sandbox.kopokopo.com", StringComparison.OrdinalIgnoreCase) || !location.IsDefaultPort ||
                    !string.IsNullOrEmpty(location.UserInfo) || !string.IsNullOrEmpty(location.Query) || !string.IsNullOrEmpty(location.Fragment) ||
                    !location.AbsolutePath.StartsWith("/api/v2/incoming_payments/", StringComparison.Ordinal) ||
                    !Guid.TryParseExact(location.AbsolutePath.Substring("/api/v2/incoming_payments/".Length), "D", out var id))
                {
                    ModelState.AddModelError(string.Empty, "Sandbox accepted the request but did not return a valid payment location. Do not retry until you check the sandbox dashboard.");
                    return View(stkPushViewModel);
                }
                TempData["PaymentAccepted"] = "Request accepted; this does not mean payment succeeded.";
                return RedirectToAction(nameof(MpesaPaymentStatus), new { id });
            }
            catch (KopokopoAPIException ex)
            {
                ModelState.AddModelError(string.Empty, $"Sandbox API error (HTTP {(int)ex.StatusCode}): {LimitError(ex.Message)}");
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException || ex is System.Text.Json.JsonException || ex is InvalidOperationException)
            {
                _logger.LogWarning("Sandbox payment request failed: {ErrorType}", ex.GetType().Name);
                ModelState.AddModelError(string.Empty, "Could not complete the sandbox request. Check configuration and connectivity; if the request may have been sent, check the dashboard before retrying.");
            }
            return View(stkPushViewModel);
        }

        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> MpesaPaymentStatus(string? id)
        {
            if (!IsLocalRequest()) return StatusCode(StatusCodes.Status403Forbidden);
            var model = new PaymentStatusViewModel { Id = id ?? "" };
            if (string.IsNullOrEmpty(id)) return View(model);
            if (!Guid.TryParseExact(id, "D", out var paymentId))
            {
                ModelState.AddModelError(nameof(model.Id), "Enter a payment request ID (UUID), not a URL.");
                return View(model);
            }
            try
            {
                var result = await _kopokopoClient.QueryMpesaPaymentAsync(new MpesaPaymentStatusRequest { Id = paymentId.ToString("D") },
                    await RetrieveAccessToken(), "api/v2/incoming_payments/", HttpContext.RequestAborted);
                if (result?.Data?.Attributes == null)
                    ModelState.AddModelError(string.Empty, "Sandbox returned an incomplete payment response.");
                else
                    model.Result = result;
            }
            catch (KopokopoAPIException ex)
            {
                ModelState.AddModelError(string.Empty, $"Sandbox API error (HTTP {(int)ex.StatusCode}): {LimitError(ex.Message)}");
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException || ex is System.Text.Json.JsonException || ex is InvalidOperationException)
            {
                _logger.LogWarning("Sandbox status request failed: {ErrorType}", ex.GetType().Name);
                ModelState.AddModelError(string.Empty, "Could not retrieve the sandbox status. Check configuration and connectivity.");
            }
            return View(model);
        }

        private bool IsLocalRequest() => HttpContext.Connection.RemoteIpAddress is { } address && IPAddress.IsLoopback(address);

        private static string LimitError(string? error) => string.IsNullOrWhiteSpace(error) ? "No error details were returned." : error.Substring(0, Math.Min(error.Length, 1000));

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }

        private async Task<string> RetrieveAccessToken()
        {
            if (string.IsNullOrWhiteSpace(_kopokopoApiConfiguration.ClientId) || string.IsNullOrWhiteSpace(_kopokopoApiConfiguration.ClientSecret))
                throw new InvalidOperationException("Sandbox credentials are not configured.");
            var cacheKey = "KopokopoAccessToken";

            if (_memoryCache.TryGetValue(cacheKey, out string? kopokopoAccessToken) && !string.IsNullOrWhiteSpace(kopokopoAccessToken))
            {
                _logger.LogInformation("Getting token from memory...");
                return kopokopoAccessToken;
            }
            else
            {
                _logger.LogInformation("Getting token from Mpesa Server...");
                KopokopoApplicationAuthorizationRequest kopokopoApplicationAuthorizationRequest = new KopokopoApplicationAuthorizationRequest();
                kopokopoApplicationAuthorizationRequest.ClientId = _kopokopoApiConfiguration.ClientId;
                kopokopoApplicationAuthorizationRequest.ClientSecret = _kopokopoApiConfiguration.ClientSecret;

                var results = await _kopokopoClient.GetOAuthTokenAsync(kopokopoApplicationAuthorizationRequest, KopokopoRequestEndpoint.OAuthToken);
                kopokopoAccessToken = results.AccessToken;

                if (string.IsNullOrWhiteSpace(kopokopoAccessToken))
                    throw new InvalidOperationException("Sandbox did not return an access token.");

                // Set cache options
                var cacheEntryOptions = new MemoryCacheEntryOptions().SetAbsoluteExpiration(TimeSpan.FromSeconds(Math.Max(1, Math.Min(3540, results.ExpiresIn - 60))));

                // Save data in cache
                if (results.ExpiresIn > 60) _memoryCache.Set(cacheKey, kopokopoAccessToken, cacheEntryOptions);

                return kopokopoAccessToken;
            }
        }
    }
}