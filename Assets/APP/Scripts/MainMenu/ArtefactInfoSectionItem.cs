using System.Collections.Generic;
using UnityEngine;

public class ArtefactInfoSectionItem : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform itemContainer;
    [SerializeField] private ArtefactInfoTextItem infoTextPrefab;

    private readonly List<ArtefactInfoTextItem> spawnedItems = new List<ArtefactInfoTextItem>();

    public void Setup(ArtefactSectionData sectionData)
    {
        ClearItems();

        if (sectionData == null || sectionData.ArtefactInfos == null || infoTextPrefab == null)
            return;

        Transform parent = itemContainer != null ? itemContainer : transform;

        foreach (var info in sectionData.ArtefactInfos)
        {
            ArtefactInfoTextItem newItem = Instantiate(infoTextPrefab, parent);
            newItem.Setup(info);
            spawnedItems.Add(newItem);
        }
    }

    public void ClearItems()
    {
        for (int i = 0; i < spawnedItems.Count; i++)
        {
            if (spawnedItems[i] != null)
            {
                Destroy(spawnedItems[i].gameObject);
            }
        }
        spawnedItems.Clear();
    }
}