namespace Auth.Application.Exceptions;

public class UserValidationException(string message) : Exception($"Ошибка валидации: {message}");
