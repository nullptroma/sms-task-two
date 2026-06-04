namespace Sms.Environment;

public sealed class EnvironmentVariableStoreException : Exception
{
    public EnvironmentVariableStoreException(string message)
        : base(message)
    {
    }

    public EnvironmentVariableStoreException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
