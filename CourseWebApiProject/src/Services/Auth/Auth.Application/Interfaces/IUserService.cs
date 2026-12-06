using Auth.Application.Dto;

namespace Auth.Application.Interfaces;

public interface IUserService
{
    Task<UserInfo> AddUser(UserCreate userCreate);

    Task<string> Login(LoginRequest loginRequest);
}
