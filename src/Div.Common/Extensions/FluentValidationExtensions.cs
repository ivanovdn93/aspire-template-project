using Div.Common.Models.Responses;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;

namespace Div.Common.Extensions;

/// <summary>
/// Extension methods for integrating FluentValidation with Common Result&lt;T&gt; pattern.
/// </summary>
public static class FluentValidationExtensions
{
    /// <summary>
    /// Registers all FluentValidation validators from the specified assembly.
    /// </summary>
    /// <param name="services">Service collection.</param>
    /// <param name="assembly">Assembly to scan for validators.</param>
    /// <param name="lifetime">Service lifetime for validators (default: Scoped).</param>
    /// <returns>Service collection for chaining.</returns>
    public static IServiceCollection AddCustomValidators(
        this IServiceCollection services,
        Assembly assembly,
        ServiceLifetime lifetime = ServiceLifetime.Scoped)
    {
        ArgumentNullException.ThrowIfNull(assembly);

        services.AddValidatorsFromAssembly(assembly, lifetime);

        return services;
    }

    /// <summary>
    /// Registers all FluentValidation validators from multiple assemblies.
    /// </summary>
    /// <param name="services">Service collection.</param>
    /// <param name="assemblies">Assemblies to scan for validators.</param>
    /// <param name="lifetime">Service lifetime for validators (default: Scoped).</param>
    /// <returns>Service collection for chaining.</returns>
    public static IServiceCollection AddCustomValidators(
        this IServiceCollection services,
        IEnumerable<Assembly> assemblies,
        ServiceLifetime lifetime = ServiceLifetime.Scoped)
    {
        ArgumentNullException.ThrowIfNull(assemblies);

        foreach (var assembly in assemblies)
        {
            services.AddValidatorsFromAssembly(assembly, lifetime);
        }

        return services;
    }

    /// <summary>
    /// Validates an object using FluentValidation and returns a Result&lt;T&gt;.
    /// </summary>
    /// <typeparam name="T">Type of object to validate.</typeparam>
    /// <param name="validator">FluentValidation validator.</param>
    /// <param name="instance">Instance to validate.</param>
    /// <returns>Result&lt;T&gt; containing the validated instance or validation errors.</returns>
    public static async Task<Result<T>> ValidateAsResultAsync<T>(
        this IValidator<T> validator,
        T instance)
    {
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(instance);

        var validationResult = await validator.ValidateAsync(instance);

        return validationResult.IsValid
            ? Result.Success(instance)
            : Result.Failure<T>(ConvertToError(validationResult));
    }

    /// <summary>
    /// Validates an object using FluentValidation synchronously and returns a Result&lt;T&gt;.
    /// </summary>
    /// <typeparam name="T">Type of object to validate.</typeparam>
    /// <param name="validator">FluentValidation validator.</param>
    /// <param name="instance">Instance to validate.</param>
    /// <returns>Result&lt;T&gt; containing the validated instance or validation errors.</returns>
    public static Result<T> ValidateAsResult<T>(
        this IValidator<T> validator,
        T instance)
    {
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(instance);

        var validationResult = validator.Validate(instance);

        return validationResult.IsValid
            ? Result.Success(instance)
            : Result.Failure<T>(ConvertToError(validationResult));
    }

    /// <summary>
    /// Converts FluentValidation ValidationResult to Div.Common Error object.
    /// </summary>
    /// <param name="validationResult">FluentValidation result.</param>
    /// <returns>Error object with validation failures.</returns>
    public static Error ConvertToError(this ValidationResult validationResult)
    {
        ArgumentNullException.ThrowIfNull(validationResult);

        if (validationResult.IsValid)
        {
            throw new InvalidOperationException("Cannot convert successful validation result to error");
        }

        var errors = validationResult.Errors
            .GroupBy(e => e.PropertyName)
            .ToDictionary(
                g => g.Key, 
                    object (g) => g.Select(e => e.ErrorMessage).ToArray()
            );

        return new Error(
            "VALIDATION_ERROR",
            Metadata: errors);
    }

    /// <summary>
    /// Validates an object and throws ValidationException if validation fails.
    /// Use this for fail-fast scenarios where you want exceptions instead of Result&lt;T&gt;.
    /// </summary>
    /// <typeparam name="T">Type of object to validate.</typeparam>
    /// <param name="validator">FluentValidation validator.</param>
    /// <param name="instance">Instance to validate.</param>
    /// <returns>The validated instance.</returns>
    /// <exception cref="ValidationException">Thrown when validation fails.</exception>
    public static async Task<T> ValidateAndThrowAsync<T>(
        this IValidator<T> validator,
        T instance)
    {
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(instance);

        await validator.ValidateAndThrowAsync(instance);
        return instance;
    }

    /// <summary>
    /// Ensures validation passes before executing an operation.
    /// Combines validation with Result&lt;T&gt; pattern for fluent API.
    /// </summary>
    /// <typeparam name="T">Type of object to validate.</typeparam>
    /// <param name="instance">Instance to validate.</param>
    /// <param name="validator">FluentValidation validator.</param>
    /// <returns>Result&lt;T&gt; containing validated instance or validation errors.</returns>
    public static async Task<Result<T>> EnsureValidAsync<T>(
        this T instance,
        IValidator<T> validator)
    {
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(instance);

        return await validator.ValidateAsResultAsync(instance);
    }

    /// <summary>
    /// Ensures validation passes before executing an operation (synchronous).
    /// Combines validation with Result&lt;T&gt; pattern for fluent API.
    /// </summary>
    /// <typeparam name="T">Type of object to validate.</typeparam>
    /// <param name="instance">Instance to validate.</param>
    /// <param name="validator">FluentValidation validator.</param>
    /// <returns>Result&lt;T&gt; containing validated instance or validation errors.</returns>
    public static Result<T> EnsureValid<T>(
        this T instance,
        IValidator<T> validator)
    {
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(instance);

        return validator.ValidateAsResult(instance);
    }
}
