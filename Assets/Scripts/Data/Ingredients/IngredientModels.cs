using System;

[Serializable]
public sealed class IngredientCatalogItem
{
    public string source;
    public string itemCd;
    public string itemName;
    public string displayName;
}

[Serializable]
internal sealed class IngredientCatalogCollection
{
    public IngredientCatalogItem[] items;
}

[Serializable]
public sealed class IngredientPriceRow
{
    public string subType;
    public string region;
    public int price;
    public string unit;
    public string priceDate;
}

[Serializable]
public sealed class IngredientResponse
{
    public string source;
    public string category;
    public string itemCd;
    public string itemName;
    public IngredientPriceRow[] prices;
    public string priceDate;
}
