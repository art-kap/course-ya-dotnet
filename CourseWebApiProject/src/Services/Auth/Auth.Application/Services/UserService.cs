using Auth.Application.Dto;
using Auth.Application.Exceptions;
using Auth.Application.Interfaces;
using Auth.Application.Mappings;
using Auth.Domain.Entities;
using System.Security.Authentication;

namespace Auth.Application.Services;

public class UserService(IUserRepository userStore, IPasswordHasher passwordHasher,
    IJwtTokenGenerator jwtTokenGenerator) : IUserService
{
    private readonly IUserRepository _userStore = userStore;
    private readonly IPasswordHasher _passwordHasher = passwordHasher;
    private readonly IJwtTokenGenerator _jwtTokenGenerator = jwtTokenGenerator;

    public async Task<UserInfo> AddUser(UserCreate userCreate)
    {
        if (string.IsNullOrWhiteSpace(userCreate.Login))
        {
            throw new UserValidationException("пустой логин");
        }

        if (string.IsNullOrEmpty(userCreate.Password))
        {
            throw new UserValidationException("пустой пароль");
        }

        if (await _userStore.FindByLogin(userCreate.Login) != null)
        {
            throw new LoginAlreadyExistsException(userCreate.Login);
        }

        var newUser = User.Create(userCreate.Login, _passwordHasher.Hash(userCreate.Password), userCreate.Role);
        await _userStore.Add(newUser);

        return newUser.ToInfo();
    }

    public async Task<string> Login(LoginRequest loginRequest)
    {
        var user = await _userStore.FindByLogin(loginRequest.Login) ?? throw new AuthenticationException();

        if (!_passwordHasher.Verify(loginRequest.Password, user.PasswordHash))
        {
            throw new AuthenticationException();
        }

        return _jwtTokenGenerator.GenerateToken(user);
    }
}
