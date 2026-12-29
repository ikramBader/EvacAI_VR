using UnityEngine;

namespace EvacAI.SummaryUI
{
    // Render in both eyes after the scene so nearby walls cannot hide results.
    internal sealed class HeadsetPanel : MonoBehaviour
    {
        TextMesh label;
        MeshRenderer letters;
        Transform backdrop;
        Material ink, background;
        string previous;
        bool wasRunning;

        internal void Initialize()
        {
            var shader = Resources.Load<Shader>("HeadsetOverlay");
            label = TrialSceneSetup.Label(transform, Vector3.zero, .04f);
            label.fontSize = 96;
            label.characterSize = .005f;
            label.lineSpacing = 1.15f;
            letters = label.GetComponent<MeshRenderer>();
            ink = new Material(shader) { mainTexture = label.font.material.mainTexture, renderQueue = 4001 };
            letters.sharedMaterial = ink;
            letters.sortingOrder = 101;

            var card = GameObject.CreatePrimitive(PrimitiveType.Quad);
            card.name = "Reading background";
            card.GetComponent<Collider>().enabled = false;
            backdrop = card.transform;
            backdrop.SetParent(transform, false);
            backdrop.localPosition = Vector3.forward * .003f;
            background = new Material(shader) { renderQueue = 4000 };
            background.SetColor("_Tint", new Color(.018f, .045f, .085f, .96f));
            var renderer = card.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = background;
            renderer.sortingOrder = 100;
            gameObject.SetActive(false);
        }

        internal void Show(string content, bool running = false)
        {
            if (previous == content && wasRunning == running) return;
            previous = content;
            wasRunning = running;
            gameObject.SetActive(!string.IsNullOrEmpty(content));
            label.text = content;
            if (!gameObject.activeSelf) return;
            transform.localPosition = new Vector3(0, running ? .42f : 0, 1.5f);
            var bounds = letters.localBounds.size;
            float scale = Mathf.Min(.061f / label.characterSize,
                1.34f / Mathf.Max(.001f, bounds.x),
                (running ? .30f : .89f) / Mathf.Max(.001f, bounds.y));
            label.transform.localScale = Vector3.one * scale;
            backdrop.localScale = new Vector3(bounds.x * scale + .12f, bounds.y * scale + .09f, 1);
        }

        void OnDestroy()
        {
            if (ink) Destroy(ink);
            if (background) Destroy(background);
        }
    }
}
