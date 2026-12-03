using UnityEngine;

namespace Ashfall
{
    /// <summary>Slow drifting motes around the camera; pure atmosphere.</summary>
    public class AmbientDust : MonoBehaviour
    {
        public Sprite dustSprite;
        public int sortingOrder = 28;

        private void Start()
        {
            ParticleSystem ps = gameObject.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.duration = 8f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 13f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.22f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.18f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.75f, 0.82f, 0.95f, 0.22f), new Color(0.95f, 0.83f, 0.62f, 0.16f));
            main.gravityModifier = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 90;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 7f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(32f, 18f, 1f);
            shape.position = new Vector3(0f, 0f, 4f);

            ParticleSystemRenderer psr = ps.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sortingOrder = sortingOrder;
            Material mat = new Material(Shader.Find("Sprites/Default"));
            if (dustSprite != null) mat.mainTexture = dustSprite.texture;
            mat.color = Color.white;
            psr.material = mat;

            ps.Play();
        }
    }
}
