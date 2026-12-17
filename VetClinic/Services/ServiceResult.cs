namespace VetClinic.Services;

public class ServiceResult
{
    public bool Succeeded { get; init; }
    public string Message { get; init; } = string.Empty;
    public int StatusCode { get; init; } = 200;

    public static ServiceResult Ok(string message = "İşlem başarıyla tamamlandı.") =>
        new() { Succeeded = true, Message = message, StatusCode = 200 };

    public static ServiceResult Fail(string message, int statusCode = 400) =>
        new() { Succeeded = false, Message = message, StatusCode = statusCode };

    public static ServiceResult NotFound(string message = "İstenen kayıt bulunamadı.") =>
        new() { Succeeded = false, Message = message, StatusCode = 404 };

    public static ServiceResult Forbidden(string message = "Bu işlem veya kayıt için erişim yetkiniz bulunmuyor.") =>
        new() { Succeeded = false, Message = message, StatusCode = 403 };
}

public class ServiceResult<T> : ServiceResult
{
    public T? Data { get; init; }

    public static ServiceResult<T> Ok(T data, string message = "İşlem başarıyla tamamlandı.") =>
        new() { Succeeded = true, Data = data, Message = message, StatusCode = 200 };

    public static ServiceResult<T> Created(T data, string message = "Kayıt başarıyla oluşturuldu.") =>
        new() { Succeeded = true, Data = data, Message = message, StatusCode = 201 };

    public new static ServiceResult<T> Fail(string message, int statusCode = 400) =>
        new() { Succeeded = false, Message = message, StatusCode = statusCode };

    public new static ServiceResult<T> NotFound(string message = "İstenen kayıt bulunamadı.") =>
        new() { Succeeded = false, Message = message, StatusCode = 404 };

    public new static ServiceResult<T> Forbidden(string message = "Bu işlem veya kayıt için erişim yetkiniz bulunmuyor.") =>
        new() { Succeeded = false, Message = message, StatusCode = 403 };
}
