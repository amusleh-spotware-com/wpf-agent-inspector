namespace WpfAgentInspector.Agent.Inspection;

internal sealed record ElementCondition(string? Property, string? Expected, bool Gone)
{
    public string Describe(string selector) =>
        Gone ? selector + " to disappear" : Property is null ? selector + " to exist" : selector + "." + Property + (Expected is null ? " to be non-null" : " == " + Expected);

    public string? Check(object element)
    {
        if (Property is null)
            return Inspection.Describe.Node(element);

        var value = MemberPath.Read(element, Property).Value;
        var met = Expected is null ? value is not null : Values.Same(value, Expected);

        return met ? Inspection.Describe.Short(element) + " ." + Property + " = " + ValueText.Format(value) : null;
    }

    public string Current(object element) =>
        Property is null ? Inspection.Describe.Node(element) : Inspection.Describe.Short(element) + " ." + Property + " = " + ValueText.Format(MemberPath.Read(element, Property).Value);
}
