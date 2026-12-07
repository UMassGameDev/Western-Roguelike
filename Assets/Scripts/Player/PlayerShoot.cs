/*******************************************************
* Script:      PlayerShoot.cs
* Author(s):   Nicholas Johnson
* 
* Description:
*    This script handles player shooting.
*******************************************************/

using UnityEngine;

/// <summary>
///     PlayerShoot is a component that allows shooting as if the attached object
///     was the player. It should only be attached to the player.
/// </summary>
/// <remarks> 
///     As of 11/1/2025, this script assumes a fixed weapon; the revolver. This script
///     should be modified to handle other weapons smoothly when the time comes to implement them.
/// </remarks>
/// <seealso cref="PlayerAim">How the player aims.</seealso>
/// <seealso cref="Bullet">Bullet currently fired.</seealso>
public class PlayerShoot : MonoBehaviour
{
    [SerializeField, Tooltip("Where the bullet is spawned.")]
    Transform muzzle;
    [SerializeField, Tooltip("The animator that controls gun animations.")]
    Animator gunAnimator;

    // Editor variables:
    [Header("Default weapon")]
    [SerializeField, Tooltip("The bullet prefab.")]
    GameObject bulletObj;
    [SerializeField, Tooltip("Whether to use the flare prefab or not.")]
    bool flareEnabled = true;
    [SerializeField, Tooltip("The muzzle flare prefab.")]
    GameObject flareObj;
    [SerializeField, Tooltip("Time until next bullet can be shot."), Min(0f)]
    float cooldown = 0.5f;
    [SerializeField, Tooltip("Bullet speed.")] 
    float bulletSpeed = 60f;
    [SerializeField, Tooltip("Bullet damage.")] 
    int bulletDamage = 1;
    [SerializeField, Tooltip("Maximum number of enemies the bullet can hit before getting destroyed.")]
    int bulletPiercing = 1;

    [Header("Audio")]
    [SerializeField, Tooltip("The sound played on Shoot().")]
    AudioClip shootSound;
    [SerializeField, Tooltip("Where <shootSound> is played.")]
    AudioSource audioSource;

    [Header("Resources")]
    [SerializeField, Tooltip("The standard bullet prefab.")]
    GameObject standardBulletPrefab;
    [SerializeField, Tooltip("The shotgun bullet prefab.")]
    GameObject shotgunBulletPrefab;

    // Internal variables:
    float lastShotTime;

    // On each update, Shoot() if mouse is clicked and gun is not on cooldown.
    void Update()
    {
        // Calculate conditions neccesary for a Shoot() to occur.
        bool mouseClicked = Input.GetMouseButton(0);
        bool onCooldown = Time.time <= lastShotTime + cooldown;

        // If mouse was clicked, Shoot() is not on cooldown, and the game is not paused, shoot.
        if (mouseClicked && !onCooldown && Time.timeScale != 0.0f)
        {
            gunAnimator.ResetTrigger("firedShot");
            gunAnimator.SetTrigger("firedShot");
            Shoot();
            lastShotTime = Time.time;  // Reset cooldown.
        }
    }

    void Shoot()
    {
        // Temporarily spawn the flare if the flare is enabled
        if (flareEnabled)
        {
            GameObject flare = Instantiate(flareObj, muzzle.position, muzzle.rotation, muzzle);
            Destroy(flare, 0.1f);
        }

        // Spawn the bullet
        GameObject bullet = Instantiate(bulletObj, transform.position, muzzle.rotation);
        if (bullet.GetComponent<Bullet>() != null)
        {
            Bullet bulletScript = bullet.GetComponent<Bullet>();
            bulletScript.SetVelocity(-muzzle.up * bulletSpeed);
            bulletScript.SetDamage(bulletDamage);
            bulletScript.SetPiercing(bulletPiercing);
            bulletScript.SetPlayerBullet(true);
            // The player's bullet appears in front of the player for a frame, so this fixes that.
            // The bullet script will automatically reenables its renderer after 1 frame.
            bulletScript.GetComponent<Renderer>().enabled = false;
        }
        else if (bullet.GetComponent<ShotgunBullet>() != null)
        {
            ShotgunBullet bulletScript = bullet.GetComponent<ShotgunBullet>();
            bulletScript.SetDamage(bulletDamage);
            bulletScript.SetPlayerBullet(true);
        }

        // Shoot sound
        bool soundInitialized = audioSource != null && shootSound != null;
        if (soundInitialized) { PlaySound(); }
    }

    void PlaySound() => audioSource.PlayOneShot(shootSound);

    public void EquipPistol()
    {
        gunAnimator.SetTrigger("equipPistol");
        bulletObj = standardBulletPrefab;
        flareEnabled = true;
        cooldown = 0.5f;
        bulletDamage = 1;
        bulletPiercing = 1;
    }

    public void EquipRifle()
    {
        bulletObj = standardBulletPrefab;        
        flareEnabled = true;
        cooldown = 1f;
        bulletDamage = 2;
        bulletPiercing = 5;
    }
    
    public void EquipShotgun()
    {
        gunAnimator.SetTrigger("equipShotgun");
        bulletObj = shotgunBulletPrefab;
        flareEnabled = false;
        cooldown = 1f;
        bulletDamage = 3;
    }
}