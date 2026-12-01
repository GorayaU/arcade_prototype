using UnityEngine;

// Muzzle flash on the end of the barrel.
// Put this prefab at the barrel tip (make the arrow pointing out of the barrel)
// and i think when use the call Play() it will have the effect every time the gun shoots.
public class MuzzleFlash : MonoBehaviour
{
    public Renderer front;      
    public Renderer[] sides;    

    public float size = 1f;          // pistol 0.6, rifle 1, shotgun 1.5 *i think*
    public float duration = 0.05f;   
    public Color tint = new Color(1f, 0.78f, 0.5f, 0.5f);
    public bool keepWorldSize = true;   // ignore the gun model's scale

    float timer = -1f;  

    void Awake()
    {
        // if the gun is scaled, undo it so the flash is always the same size
        if (keepWorldSize)
        {
            Vector3 world = transform.lossyScale;
            Vector3 local = transform.localScale;
            transform.localScale = new Vector3(local.x / world.x, local.y / world.y, local.z / world.z);
        }

        ShowFlash(false);
    }

    public void Play()
    {
        timer = 0f;

        // pick a random picture for each part and spin it, so no two shots look the same
        RandomPicture(front);
        front.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));

        float spin = Random.Range(0f, 180f);
        for (int i = 0; i < sides.Length; i++)
        {
            RandomPicture(sides[i]);
            sides[i].transform.localRotation = Quaternion.Euler(0f, 0f, spin + i * 90f) * Quaternion.Euler(0f, -90f, 0f);
        }

        ShowFlash(true);
    }

    void Update()
    {
        if (timer < 0f) return;   // not playing

        timer += Time.deltaTime;
        float progress = timer / duration;   

        if (progress >= 1f)
        {
            ShowFlash(false);
            timer = -1f;
            return;
        }

        float grow = Mathf.Lerp(0.7f, 1.25f, progress);
        Color color = tint;
        color.a = tint.a * (1f - progress);

        front.transform.localScale = Vector3.one * 0.16f * size * grow;
        front.material.SetColor("_TintColor", color);

        float length = 0.34f * size * grow;
        foreach (Renderer side in sides)
        {
            side.transform.localScale = new Vector3(length, length, 1f);
            side.transform.localPosition = new Vector3(0f, 0f, length / 2f);  
            side.material.SetColor("_TintColor", color);
        }
    }

    // each texture holds 4 pictures in a 2x2 grid, ao only use one of the 4
    void RandomPicture(Renderer r)
    {
        int pick = Random.Range(0, 4);
        r.material.mainTextureScale = new Vector2(0.5f, 0.5f);
        r.material.mainTextureOffset = new Vector2((pick % 2) * 0.5f, (pick / 2) * 0.5f);
    }

    void ShowFlash(bool show)
    {
        front.enabled = show;
        foreach (Renderer side in sides)
        {
            side.enabled = show;
        }
    }
}
