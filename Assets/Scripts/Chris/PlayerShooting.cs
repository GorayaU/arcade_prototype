using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerShooting : MonoBehaviour
{
    // Input actions
    [SerializeField] InputActionAsset InputActions;
    InputAction shoot;
    InputAction reload;
    InputAction switchWeapon;

    // Shooting variables
    [Header("Shooting")]
    [SerializeField] GameObject bulletPrefab;
    [SerializeField] GameObject shellPrefab;
    [SerializeField] Transform spawnLocation;
    [SerializeField] MuzzleFlash flash;
    [SerializeField] float bulletSpeed = 80.0f;
    string weaponName = "Pistol";
    [SerializeField] float fireRate = 0.35f;
    bool attacking;
    [SerializeField] float reloadSpeed = 0.8f;
    bool reloading;
    [SerializeField] float weaponDamage = 15f;
    float pelletSpread;
    float bulletRange;
    AudioClip shootSound;

    PlayerMelee playerMelee;

    // Ammo variables
    [SerializeField] int clipSize = 12;
    int maxReserveAmmo;
    int reserveAmmo;
    int otherReserveAmmo;
    int currentAmmo;
    int previousAmmo;
    Transform cameraTransform;

    // Weapon switching variables
    [Header("Switching")]
    [SerializeField] WeaponLocation weaponLocation;
    WeaponStats weapon1Data;
    WeaponDefinition weapon1Definition;
    WeaponStats weapon2Data;
    WeaponDefinition weapon2Definition;
    [SerializeField] float switchSpeed = 0.6f;
    bool weapon1Equipped;
    bool switching;

    // UI variables
    [Header("UI")]
    [SerializeField] TextMeshProUGUI ammoText;
    [SerializeField] TextMeshProUGUI weaponNameText;

    void OnEnable()
    {
        InputActions.FindActionMap("Player").Enable();
    }

    void OnDisable()
    {
        InputActions.FindActionMap("Player").Disable();
    }

    public float GetWeaponDamage()
    {
        return weaponDamage;
    }

    public float GetBulletRange()
    {
        return bulletRange;
    }

    public bool GetReloading()
    {
        return reloading;
    }

    public bool GetSwitching()
    {
        return switching;
    }

    void Awake()
    {
        shoot = InputSystem.actions.FindAction("Attack");
        reload = InputSystem.actions.FindAction("Reload");
        switchWeapon = InputSystem.actions.FindAction("Switch Weapon");
        attacking = false;
        reloading = false;
        cameraTransform = Camera.main.transform;
        playerMelee = GetComponent<PlayerMelee>();

        // Assigning the player's first weapon
        weapon1Data = GetComponent<CurrentWeapon>().GetPistolData();
        weapon1Definition = GetComponent<CurrentWeapon>().GetPistolDefinition();
        
        // Updating UI information
        ammoText.text = $"Ammo: {currentAmmo}/{reserveAmmo}";
        weaponNameText.text = weaponName;
    }

    void Update()
    {
        if (!PauseMenu.IsPaused)
        {
            // Repeatedly calls the function to shoot after the attack input is performed
            if (shoot.WasPerformedThisFrame() && !attacking)
            {
                InvokeRepeating("ShootProjectile", 0f, fireRate);
                // Coroutine prevents the player from spamming the shoot input to fire faster
                StartCoroutine(ShootWaitTime());
            }
            // After the attack input is released, the shoot function will stop being called
            else if (shoot.WasReleasedThisFrame())
            {
                CancelInvoke();
            }

            // Starts reloading the player's weapon if their ammo isn't full
            if (reload.WasPerformedThisFrame() && currentAmmo != clipSize && reserveAmmo > 0 && !playerMelee.GetIsMeleeAttacking())
            {
                StartCoroutine(ReloadTimer());
            }

            if (switchWeapon.WasPerformedThisFrame() && !switching && !playerMelee.GetIsMeleeAttacking())
            {
                StartCoroutine(SwitchWeaponDelay());
                switching = true;
            }
        }
    }

    void ShootProjectile()
    {
        if (currentAmmo > 0 && !reloading && !switching)
        {
            if (weaponName == "Shotgun")
            {
                // Picks a random direction for each pellet to travel
                Vector3 point = Random.insideUnitCircle * pelletSpread;
                point.z = 1;
                Vector3 direction = cameraTransform.rotation * point;

                for (int i = 0; i < 12; i++)
                {
                    GameObject bullet = Instantiate(shellPrefab, spawnLocation.position, cameraTransform.rotation);
                    bullet.GetComponent<Rigidbody>().linearVelocity = direction * bulletSpeed;

                    point = Random.insideUnitCircle * pelletSpread;
                    point.z = 1;
                    direction = cameraTransform.rotation * point;
                }
            }
            else
            {
                GameObject bullet = Instantiate(bulletPrefab, spawnLocation.position, cameraTransform.rotation);
                bullet.GetComponent<Rigidbody>().linearVelocity = cameraTransform.forward * bulletSpeed;
            }

            // Plays shooting sound
            AudioSource.PlayClipAtPoint(shootSound, transform.position);

            // Plays muzzle flash VFX
            flash.Play();

            // Updates the player's ammo
            currentAmmo--;
            ammoText.text = $"Ammo: {currentAmmo}/{reserveAmmo}";

            StartCoroutine(CameraShakeTime());
        }
    }

    // Sets the player's second weapon depending on the name given
    public void AssignSecondWeapon(string name)
    {
        if (name == "Rifle")
        {
            weapon2Data = GetComponent<CurrentWeapon>().GetARifleData();
            weapon2Definition = GetComponent<CurrentWeapon>().GetRifleDefinition();
        }
        else
        {
            weapon2Data = GetComponent<CurrentWeapon>().GetShotgunData();
            weapon2Definition = GetComponent<CurrentWeapon>().GetShotgunDefinition();
        }

        // Sorting the ammo variables
        currentAmmo = weapon2Data.clipSize;
        previousAmmo = weapon1Data.clipSize;
        reserveAmmo = weapon2Data.clipSize * weapon2Definition.startingSpareMagazines;
        otherReserveAmmo = weapon1Data.clipSize * weapon1Definition.startingSpareMagazines;
        SwitchWeapon(weapon1Data, weapon1Definition, currentAmmo, reserveAmmo);
        weapon1Equipped = true;
        switching = false;

        ammoText.text = $"Ammo: {currentAmmo}/{reserveAmmo}";
        weaponNameText.text = weaponName;
    }

    void SwitchWeapon(WeaponStats newStats, WeaponDefinition newDef, int ammo, int reserve)
    {
        weaponLocation.WeaponSwitched(newStats.index);
        weaponName = newStats.name;
        fireRate = newStats.fireRate;
        reloadSpeed = newStats.reloadSpeed;
        weaponDamage = newStats.damage;
        clipSize = newStats.clipSize;
        pelletSpread = newStats.spread;
        bulletRange = newStats.range;
        shootSound = newStats.attackSound;

        weaponNameText.text = weaponName;
        maxReserveAmmo = clipSize * newDef.maxSpareMagazines;
        currentAmmo = previousAmmo;
        reserveAmmo = otherReserveAmmo;

        // Records the ammo of the weapon held before switching
        previousAmmo = ammo;
        otherReserveAmmo = reserve;
    }

    IEnumerator ShootWaitTime()
    {
        attacking = true;
        yield return new WaitForSeconds(fireRate);
        attacking = false;
    }

    IEnumerator CameraShakeTime()
    {
        if (GetComponentInChildren<CameraShake>() != null)
        {
            // Triggers a shake effect for a short time
            GetComponentInChildren<CameraShake>().enabled = true;
            yield return new WaitForSeconds(0.15f);
            GetComponentInChildren<CameraShake>().enabled = false;
        }
        else
        {
            Debug.Log("No camera shake script detected!");
            yield return null;
        }
    }

    IEnumerator ReloadTimer()
    {
        reloading = true;
        yield return new WaitForSeconds(reloadSpeed);

        if (reserveAmmo >= clipSize)
        {
            reserveAmmo -= clipSize - currentAmmo;
            currentAmmo = clipSize;
        }
        else
        {
            int currentReserve = reserveAmmo;
            reserveAmmo -= clipSize - currentAmmo;
            currentAmmo += currentReserve;

            // Ensures the ammo won't go over the clip size
            if (currentAmmo > clipSize)
            {
                currentAmmo = clipSize;
            }

            // Ensures the reserve ammo isn't negative
            if (reserveAmmo < 0)
            {
                reserveAmmo = 0;
            }
        }
        ammoText.text = $"Ammo: {currentAmmo}/{reserveAmmo}";
        reloading = false;
    }

    IEnumerator SwitchWeaponDelay()
    {
        yield return new WaitForSeconds(switchSpeed);

        // The current weapon will stop firing when switching
        CancelInvoke();

        if (weapon1Equipped)
        {
            SwitchWeapon(weapon2Data, weapon2Definition, currentAmmo, reserveAmmo);
            weapon1Equipped = false;
        }
        else
        {
            SwitchWeapon(weapon1Data, weapon1Definition, currentAmmo, reserveAmmo);
            weapon1Equipped = true;
        }

        switching = false;
        ammoText.text = $"Ammo: {currentAmmo}/{reserveAmmo}";
    }

    void OnTriggerEnter(Collider other)
    {
        // Will trigger if the object has the "Pickup" layer
        if (other.gameObject.layer == 10)
        {
            reserveAmmo += clipSize;
            if (reserveAmmo > maxReserveAmmo)
            {
                reserveAmmo = maxReserveAmmo;
            }
            ammoText.text = $"Ammo: {currentAmmo}/{reserveAmmo}";
        }
    }
}
