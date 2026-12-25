using KingOfNothing.World;
using UnityEditor;

namespace KingOfNothing.EditorTools
{
    /// <summary>
    /// kon22 (second test round): the Kukla burns and can be torn down by an attack order like any other building;
    /// only training on it never harms it. It no longer stands up again by itself, so its description changes.
    /// </summary>
    public static partial class DefaultMapAssetsBuilder
    {
        const string DummyDescription = "Askerler boş vakitlerinde ona vurur: tehlikesiz öğrenme (talim ona zarar vermez). "
            + "Saldır emriyle ya da yangınla yıkılabilir; yıkılırsa onarılana kadar yıkık kalır.";

        static void BuildKon22()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:BuildingDefinition"))
            {
                var def = AssetDatabase.LoadAssetAtPath<BuildingDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (def == null || def.buildingType != BuildingType.Scarecrow || def.description == DummyDescription) continue;
                def.description = DummyDescription;
                EditorUtility.SetDirty(def);
            }
        }
    }
}
