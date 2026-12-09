namespace Qlcheck.Languages.CSharp.Catalog;

internal static class SqlText
{
    private static readonly HashSet<string> Keywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "SELECT", "INSERT", "UPDATE", "DELETE", "MERGE", "JOIN", "WHERE", "HAVING",
        "VALUES", "UNION", "RETURNING", "TRUNCATE", "DISTINCT", "INNER", "OUTER",
        "LIMIT", "OFFSET", "NULLS", "NULLIF", "COALESCE", "ISNULL", "VARCHAR",
        "NVARCHAR", "COUNT", "CAST", "CASE", "WHEN", "THEN", "ELSE", "ORDER",
        "GROUP", "FROM", "INTO", "EXISTS", "BETWEEN", "LIKE", "ASC", "DESC",
        "OVER", "PARTITION", "LEFT", "RIGHT", "FULL", "CROSS", "WITH", "SET",
    };

    // The words a junction of two SQL pieces may glue (plan 29, D7): the words above and the short ones too common in
    // prose to make text look like SQL.
    private static readonly HashSet<string> JunctionKeywords = new(Keywords.Concat(["AND", "OR", "NOT", "IN", "ON", "AS", "BY", "IS", "NULL", "TOP", "TABLE"]), StringComparer.OrdinalIgnoreCase);

    public static bool IsKeyword(string word) => JunctionKeywords.Contains(word);

    public static bool LooksLikeSql(string value)
    {
        var start = 0;
        for (var i = 0; i <= value.Length; i++)
        {
            if (i == value.Length || !char.IsLetter(value[i]))
            {
                if (i > start && Keywords.Contains(value[start..i]))
                {
                    return true;
                }

                start = i + 1;
            }
        }

        return false;
    }
}
