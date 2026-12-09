namespace ChatApi.Application.Exceptions;

public class NicknameTakenException : Exception
{
    public NicknameTakenException()
        : base("Этот nickname уже занят.")
    {
    }

    public NicknameTakenException(string? message)
        : base(message)
    {
    }

    public NicknameTakenException(string? message, Exception? innerException)
        : base(message, innerException)
    {
    }
}