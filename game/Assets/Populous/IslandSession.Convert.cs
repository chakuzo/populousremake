using UnityEngine;

namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        private void ShowConvert(WildConversion cast)
        {
            var effect=new GameObject("Convert Wildmen");
            effect.transform.SetParent(island.transform,false);
            effect.AddComponent<ConvertView>().Initialize(this,cast);
        }
    }
}
