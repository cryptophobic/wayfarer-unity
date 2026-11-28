using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wayfarer.Battle
{
    /// Which model stands for which unit kind (tactics' "knight", "wolf"...). Kinds without an entry
    /// are drawn as primitives. Built by Wayfarer > Build Unit Models; edit it in the inspector.
    [CreateAssetMenu(menuName = "Wayfarer/Unit Models", fileName = "UnitModels")]
    public sealed class UnitModels : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public string kind;
            public GameObject model;
            public RuntimeAnimatorController controller;
            [Tooltip("Props in the hands (children of a 'handslot') to keep; the rest are hidden")]
            public string[] props = Array.Empty<string>();
            public float scale = 0.55f;
            [Tooltip("Height on the board after scaling, for the label")]
            public float height = 1.25f;
        }

        public List<Entry> entries = new();

        public Entry For(string kind) => entries.Find(e => e.kind == kind && e.model != null);

        /// Hide the props in the model's hands (children of a 'handslot') that `keep` does not name.
        public static void KeepProps(Transform model, string[] keep)
        {
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                if (r.transform.parent != null && r.transform.parent.name.StartsWith("handslot")
                    && Array.IndexOf(keep, r.name) < 0)
                    r.gameObject.SetActive(false);
        }
    }
}
