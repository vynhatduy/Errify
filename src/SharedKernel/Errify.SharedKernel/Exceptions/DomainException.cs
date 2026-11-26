using Errify.SharedKernel.Results;

namespace Errify.SharedKernel.Exceptions;

public sealed class DomainException : Exception
{
    public DomainException(Error error)
        : base(ValidateError(error).Message)
    {
        Error = error;
    }

    public DomainException(Error error, Exception innerException)
        : base(ValidateError(error).Message, innerException)
    {
        Error = error;
    }

    public DomainException(string code, string message)
        : this(new Error(code, message))
    {
    }

    public Error Error { get; }

    public string ErrorCode => Error.Code;

    private static Error ValidateError(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);

        if (error == Error.None || string.IsNullOrWhiteSpace(error.Code))
        {
            throw new ArgumentException("DomainException requires an error with a non-empty code.", nameof(error));
        }

        return error;
    }
}
