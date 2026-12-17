namespace GelyxLabs.Application.Features.Billing;

using FluentValidation;

public sealed class CreateInvoiceCommandValidator : AbstractValidator<CreateInvoiceCommand>
{
    public CreateInvoiceCommandValidator()
    {
        RuleFor(command => command.ReceiptId).NotEmpty();
        RuleFor(command => command.Receiver.Rfc).NotEmpty().MaximumLength(13);
        RuleFor(command => command.Receiver.LegalName).NotEmpty().MaximumLength(300);
        RuleFor(command => command.Receiver.TaxRegime).NotEmpty().MaximumLength(5);
        RuleFor(command => command.Receiver.PostalCode).NotEmpty().MaximumLength(10);
        RuleFor(command => command.Receiver.CfdiUse).NotEmpty().MaximumLength(5);
        RuleFor(command => command.Receiver.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(command => command.PaymentForm).Must(form => form is null or "01" or "03" or "04" or "28" or "99")
            .WithMessage("La forma de pago debe ser 01, 03, 04, 28 o 99.");
        RuleFor(command => command.RetentionIsr).GreaterThanOrEqualTo(0).When(command => command.RetentionIsr is not null);
        RuleFor(command => command.RetentionIva).GreaterThanOrEqualTo(0).When(command => command.RetentionIva is not null);
    }
}

public sealed class CancelInvoiceCommandValidator : AbstractValidator<CancelInvoiceCommand>
{
    public CancelInvoiceCommandValidator()
    {
        RuleFor(command => command.Id).NotEmpty();
        // SAT cancellation motives.
        RuleFor(command => command.Reason).Must(reason => reason is "01" or "02" or "03" or "04")
            .WithMessage("El motivo de cancelación debe ser 01, 02, 03 o 04.");
    }
}
