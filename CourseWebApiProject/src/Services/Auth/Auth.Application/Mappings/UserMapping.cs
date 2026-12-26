using Auth.Application.Dto;
using Auth.Domain.Entities;

namespace Auth.Application.Mappings;

public static class UserMapping
{
    public static UserInfo ToInfo(this User user)
    {
        return new UserInfo(
            user.Id,
            user.Login);
    }
}
