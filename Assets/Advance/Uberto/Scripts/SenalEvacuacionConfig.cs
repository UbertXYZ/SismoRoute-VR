using System.Collections.Generic;
using UnityEngine;

public class SenalEvacuacionConfig : MonoBehaviour
{
    [Header("Senal Evacuacion Config")]
    public List<Material> senalMateriales = new List<Material>();
    public Transform PuntodeEvacuacion;

    private MeshRenderer meshRenderer;

    public void Configurar(int indiceMaterial, Transform puntoDeEvacuacion)
    {
        PuntodeEvacuacion = puntoDeEvacuacion;
        Configurar(indiceMaterial);
    }

    public void Configurar(int indiceMaterial)
    {
        if (senalMateriales == null || indiceMaterial < 0 || indiceMaterial >= senalMateriales.Count)
        {
            Debug.LogWarning($"Indice de material de senal invalido: {indiceMaterial}.", this);
            return;
        }

        Material material = senalMateriales[indiceMaterial];
        if (material == null)
        {
            Debug.LogWarning($"No hay material asignado para el indice {indiceMaterial} de la senal.", this);
            return;
        }

        if (meshRenderer == null)
            meshRenderer = GetComponent<MeshRenderer>();
        if (meshRenderer == null)
            meshRenderer = GetComponentInChildren<MeshRenderer>(true);

        if (meshRenderer == null)
        {
            Debug.LogWarning("No se encontro un MeshRenderer para configurar la senal de evacuacion.", this);
            return;
        }

        Material[] materiales = meshRenderer.sharedMaterials;
        if (materiales == null || materiales.Length == 0)
            materiales = new Material[1];

        materiales[0] = material;
        meshRenderer.sharedMaterials = materiales;
    }
}
