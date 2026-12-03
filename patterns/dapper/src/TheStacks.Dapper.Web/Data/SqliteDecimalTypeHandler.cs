using System.Data;
using System.Globalization;
using Dapper;

namespace TheStacks.Dapper.Web.Data;

/// <summary>
/// SQLite is dynamically typed: a money column can arrive as INTEGER 0 for
/// one row and REAL 2.5 for the next. Dapper's built-in decimal conversion
/// locks onto the first row's CLR type, so normalise every numeric form here.
/// </summary>
public sealed class SqliteDecimalTypeHandler : SqlMapper.TypeHandler<decimal>
{
    public override decimal Parse(object value) =>
        value switch
        {
            decimal decimalValue => decimalValue,
            long longValue => longValue,
            int intValue => intValue,
            double doubleValue => (decimal)doubleValue,
            float floatValue => (decimal)floatValue,
            string text => decimal.Parse(text, NumberStyles.Number, CultureInfo.InvariantCulture),
            _ => Convert.ToDecimal(value, CultureInfo.InvariantCulture)
        };

    public override void SetValue(IDbDataParameter parameter, decimal value)
    {
        parameter.Value = value;
    }
}
