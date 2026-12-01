namespace KopokopoSdk
{
    public static class SubscriptionEventType
    {
        public const string BuyGoodsTransactionReceived = "buygoods_transaction_received";
        public const string BuyGoodsTransactionReversed = "buygoods_transaction_reversed";
        public const string B2BTransactionReceived = "b2b_transaction_received";
        public const string B2BTransactionReversed = "b2b_transaction_reversed";
        public const string M2MTransactionReceived = "m2m_transaction_received";
        public const string SettlementTransferCompleted = "settlement_transfer_completed";
        public const string CustomerCreated = "customer_created";
        public const string CardTransactionReceived = "card_transaction_received";
        public const string CardTransactionVoided = "card_transaction_voided";
        public const string CardTransactionReversed = "card_transaction_reversed";
    }
}
