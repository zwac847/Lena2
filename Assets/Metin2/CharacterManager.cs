using UnityEngine;

public class CharacterEquipmentManager : MonoBehaviour
{
    // Baðlanacak nesneler
    public GameObject hairPrefab;
    public GameObject weaponPrefab;

    // Hedef kemiklerin isimleri
    private const string hairBoneName = "Bip01 HeadNub"; // Kafa kemiðinin adý
    private const string weaponBoneName = "equip_right_hand"; // Sað el kemiðinin adý

    void Start()
    {
        AttachEquipment(hairPrefab, hairBoneName);
        AttachEquipment(weaponPrefab, weaponBoneName);
    }

    void AttachEquipment(GameObject itemPrefab, string boneName)
    {
        // Kemiði bul
        Transform targetBone = FindChildByRecursion(transform, boneName);

        if (targetBone != null && itemPrefab != null)
        {
            // Nesneyi oluþtur ve kemiðe baðla
            GameObject attachedItem = Instantiate(itemPrefab, targetBone);

            // Pozisyon ve rotasyonu sýfýrla
            attachedItem.transform.localPosition = Vector3.zero;
            attachedItem.transform.localRotation = Quaternion.identity;
        }
        else
        {
            Debug.LogWarning($"Baðlanacak nesne veya kemik bulunamadý: {boneName}");
        }
    }

    // Alt nesnelerde kemiði arayan yardýmcý bir fonksiyon
    private Transform FindChildByRecursion(Transform parent, string name)
    {
        if (parent.name == name)
        {
            return parent;
        }

        foreach (Transform child in parent)
        {
            Transform found = FindChildByRecursion(child, name);
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }
}