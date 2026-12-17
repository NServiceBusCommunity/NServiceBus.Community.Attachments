using System.Transactions;

public static class ModuleInitializer
{
    [ModuleInitializer]
    public static void Initialize()
    {
        VerifierSettings.AddExtraSettings(_ => _.OmitTrailingIndentSpace = true);
        TransactionManager.ImplicitDistributedTransactions = true;
        VerifierSettings.InitializePlugins();
    }
}