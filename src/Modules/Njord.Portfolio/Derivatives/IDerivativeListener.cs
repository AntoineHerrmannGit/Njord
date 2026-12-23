using Njord.Domain.Trading;
namespace Njord.Portfolio.Derivatives;

/// <summary>Is told of the expiries, exercises and assignments, once the portfolio reflects them.</summary>
public interface IDerivativeListener
{
    /// <summary>A position on a derivative ended, or part of it.</summary>
    void OnDerivativeEvent(in DerivativeEvent derivativeEvent);
}
