using KopokopoSdk.Responses;

namespace KopokopoSdk.Web.ViewModels
{
	public class PaymentStatusViewModel
	{
		public string Id { get; set; } = "";
		public MpesaPaymentQueryResponse? Result { get; set; }
	}
}
