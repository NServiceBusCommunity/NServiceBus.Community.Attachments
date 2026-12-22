class DeleteBehaviorRegistration(Func<Cancel, Task<SqlConnection>> connectionBuilder, IPersister persister) :
    RegisterStep(stepId: $"{AssemblyHelper.Name}DeleteBehavior",
        behavior: typeof(DeleteBehavior),
        description: "Performs cleanup of attachments for the current message.",
        factoryMethod: _ => new DeleteBehavior(connectionBuilder, persister));