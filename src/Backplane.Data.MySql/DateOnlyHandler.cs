using System.Data;
using Dapper;

namespace Backplane.Data.MySql;

/// <summary>Lets Dapper map <c>DATE</c> columns to <see cref="DateOnly"/>, which it doesn't do by itself.</summary>
internal sealed class DateOnlyHandler : SqlMapper.TypeHandler<DateOnly>
{
    public override void SetValue(IDbDataParameter parameter, DateOnly value)
    {
        parameter.DbType = DbType.Date;
        parameter.Value = value;
    }

    public override DateOnly Parse(object value) => value is DateOnly date ? date : DateOnly.FromDateTime((DateTime)value);
}
