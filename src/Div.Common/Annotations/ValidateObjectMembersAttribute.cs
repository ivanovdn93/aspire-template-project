namespace System.Diagnostics.CodeAnalysis;

/// <summary>
/// Temporary shim for <c>ValidateObjectMembersAttribute</c> to silence SYSLIB1212 warnings
/// on older target frameworks. Remove once the attribute ships in the BCL.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
public sealed class ValidateObjectMembersAttribute : Attribute
{
}
