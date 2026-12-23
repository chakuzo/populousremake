using System.IO;
using UnityEngine;

namespace PopulousRemake
{
    public sealed partial class CharacterArt
    {
        private Material swarmMaterial;
        private Texture2D insectTexture;

        internal Color32 FlyColour(bool tribeColour) => bank.Palette[tribeColour ? 218 : 172];

        internal Material GetSwarmMaterial(string directory)
        {
            if (swarmMaterial != null) return swarmMaterial;
            swarmMaterial = new Material(Resources.Load<Shader>("SwarmInsect")) { name = "Swarm insects" };
            string path = Path.Combine(directory, "data", "d3d", "insect.png");
            if (File.Exists(path))
            {
                insectTexture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                    { name = "Original hardware insect", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                if (insectTexture.LoadImage(File.ReadAllBytes(path), true))
                {
                    swarmMaterial.SetTexture("_MainTex", insectTexture);
                    swarmMaterial.SetFloat("_HasMask", 1);
                }
            }
            return swarmMaterial;
        }

        private void DisposeSwarmArt()
        {
            if (swarmMaterial != null) Object.Destroy(swarmMaterial);
            if (insectTexture != null) Object.Destroy(insectTexture);
        }
    }
}
