using FluentValidation;

namespace NovaKart.Application.Features.Authentication.Signin;

public sealed class SigninValidator : AbstractValidator<SigninCommand>
{
    public SigninValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(128);
    }
}
