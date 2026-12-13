using UnityEngine;                    // ★ NEW
using UnityEngine.Rendering;          // ★ NEW
using UnityEngine.UI;                 // ★ NEW

// ★ NEW: An Image that draws OUTSIDE its parent Mask instead of inside it.
// Put it under a Mask (a circle) and you get a black screen with a round hole.
public class CutoutMaskImage : Image                                  // ★ NEW
{                                                                     // ★ NEW
    Material cutout;                  // ★ NEW: our own copy of the material, made once

    public override Material materialForRendering                    // ★ NEW
    {                                                                 // ★ NEW
        get                                                           // ★ NEW
        {                                                             // ★ NEW
            Material normal = base.materialForRendering;              // ★ NEW: the mask's usual "draw inside" material
            if (cutout == null) cutout = new Material(normal);        // ★ NEW
            cutout.CopyPropertiesFromMaterial(normal);                // ★ NEW
            // NotEqual = only draw where the circle is NOT.
            cutout.SetInt("_StencilComp", (int)CompareFunction.NotEqual);  // ★ NEW
            return cutout;                                            // ★ NEW
        }                                                             // ★ NEW
    }                                                                 // ★ NEW
}                                                                     // ★ NEW
