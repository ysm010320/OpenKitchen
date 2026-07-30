using UnityEngine;

namespace Simulation
{
    public class FloorColorControl : MonoBehaviour
    {
        [Header("플로어 색상 조절")]
        public Color floorColor = Color.white;

        private void Start()
        {
            Renderer rend = GetComponent<Renderer>();
            if (rend == null) return;

            if (rend.material.HasProperty("_BaseColor"))
            {
                rend.material.SetColor("_BaseColor", floorColor);
            }
            else
            {
                rend.material.color = floorColor;
            }
        }
    }
}