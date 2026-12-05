using SqlSource.Generation.Methods;

namespace SqlSource.Generation.Emitting;

/// <summary>
/// Binds a parameter for MySqlConnector, the driver of MySQL and MariaDB: a parameter the command creates, its name
/// without the <c>@</c> and its value, with no type of the driver's named, so the binding is by value alone.  Every
/// type of the family's map round-trips by value on each server and driver the family supports.  A list's null test
/// is a parameter of the list's own name, <c>DBNull.Value</c> for a null list and <c>true</c> otherwise.
/// </summary>
internal sealed class MySqlParameterBinder : ParameterBinder
{
    /// <inheritdoc />
    public override void Append(in BindingContext context, MethodParameter bound) => AppendByValue(context, bound);

    /// <inheritdoc />
    public override void AppendNullTest(in BindingContext context, MethodParameter list) =>
        _ = context
            .Builder.Append(context.Indent)
            .Append("var ")
            .Append(context.Parameter)
            .Append(" = ")
            .Append(context.Command)
            .Append(".CreateParameter();\n")
            .Append(context.Indent)
            .Append(context.Parameter)
            .Append(".ParameterName = ")
            .Append(context.NameOf(list))
            .Append(";\n")
            .Append(context.Indent)
            .Append(context.Parameter)
            .Append(".Value = ")
            .Append(context.ValueOf(list))
            .Append(" is null ? global::System.DBNull.Value : true;\n")
            .Append(context.Indent)
            .Append(context.Command)
            .Append(".Parameters.Add(")
            .Append(context.Parameter)
            .Append(");\n");
}
