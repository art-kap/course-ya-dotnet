namespace Auth.Application.Exceptions;

public class UserNotFoundException(Guid id) : Exception($"Пользователь {id} не найден.");
