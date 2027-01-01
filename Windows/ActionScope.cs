using System.Text.Json;

namespace Search;

internal static class ActionScope
{
    // Neither a partial URL nor the first of several identical pages is a
    // reliable tab identity. Leave the extension on its global action.
    internal static int? Match(string address, JsonElement rows)
    {
        if (!Address.Web(address) || rows.ValueKind != JsonValueKind.Array) return null;
        int? match = null;
        foreach (var row in rows.EnumerateArray())
        {
            if (row.ValueKind != JsonValueKind.Array || row.GetArrayLength()!=2 ||
                row[1].ValueKind!=JsonValueKind.String) return null;
            if (row[1].GetString()!=address) continue;
            if (match!=null || row[0].ValueKind!=JsonValueKind.Number ||
                !row[0].TryGetInt32(out int id) || id<0) return null;
            match = id;
        }
        return match;
    }
}
