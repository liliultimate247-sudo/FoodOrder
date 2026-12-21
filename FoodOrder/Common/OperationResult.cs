namespace FoodOrder.Common;

public enum OperationErrorCode
{
    None = 0,
    NotFound = 1,
    Forbidden = 2,
    Validation = 3,
    Conflict = 4
}

public class OperationResult
{
    public bool Success { get; protected set; }
    public string? ErrorMessage { get; protected set; }
    public OperationErrorCode ErrorCode { get; protected set; } = OperationErrorCode.None;

    public static OperationResult Ok() => new() { Success = true };

    public static OperationResult Fail(string errorMessage, OperationErrorCode errorCode = OperationErrorCode.Validation) =>
        new()
        {
            Success = false,
            ErrorMessage = errorMessage,
            ErrorCode = errorCode
        };
}

public class OperationResult<T> : OperationResult
{
    public T? Data { get; private set; }

    public static OperationResult<T> Ok(T data) => new()
    {
        Success = true,
        Data = data
    };

    public new static OperationResult<T> Fail(string errorMessage, OperationErrorCode errorCode = OperationErrorCode.Validation) =>
        new()
        {
            Success = false,
            ErrorMessage = errorMessage,
            ErrorCode = errorCode
        };
}
