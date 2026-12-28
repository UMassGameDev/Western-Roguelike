/*******************************************************
* Script:      BasicRangedEnemy.cs
* Author(s):   Alexander Art, Nicholas Johnson
* 
* Description:
*    Implements behavior for a ranged enemy.
*******************************************************/

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public class BasicRangedEnemy : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField, Tooltip("Distance moved per frame in meters per second.")]
    private float moveSpeed = 2f;
    [SerializeField, Tooltip("Distance the target can be detected when there is a clear line of sight.")]
    private float detectionRadius = 12f;
    [SerializeField, Tooltip("Distance the target will remain detected.")]
    private float persistentRadius = 20f;
    [SerializeField, Tooltip("Min distance to the target where the enemy will try to get closer.")]
    private float farRange = 5f;
    [SerializeField, Tooltip("Max distance to the target where the enemy will try to get further away.")]
    private float closeRange = 3f;

    [Header("Shooting")]
    [SerializeField, Tooltip("The bullet prefab.")]
    GameObject bulletObj;
    [SerializeField, Tooltip("The muzzle flare prefab.")]
    GameObject flareObj;
    [SerializeField, Tooltip("Where the bullet is spawned.")]
    Transform muzzle;
    [SerializeField, Tooltip("Delay between target detection and bullet firing."), Min(0f)]
    float reactionTime = 0.3f;
    [SerializeField, Tooltip("Time until next bullet can be shot."), Min(0f)]
    float cooldown = 0.5f;
    [SerializeField, Tooltip("Bullet speed.")] 
    float bulletSpeed = 60f;
    [SerializeField, Tooltip("Bullet damage.")] 
    int bulletDamage = 1;
    [SerializeField, Tooltip("Maximum bullets fired before a reload is needed.")] 
    float chambers = 6f;
    [SerializeField, Tooltip("Time needed to reload.")] 
    float reloadTime = 3f;

    [Header("Audio")]
    [SerializeField, Tooltip("The sound played on Shoot().")]
    AudioClip shootSound;
    [SerializeField, Tooltip("Where <shootSound> is played.")]
    AudioSource audioSource;

    private Rigidbody2D enemyRB;
    private Transform rotatedPart; // Components of the enemy that get rotated with the enemy as it turns
    private Transform target; // The player is the enemy's target and this gets assigned automatically
    private Camera cameraInstance;

    private Pathfinder pathfinder; // Alternative implementation: each BasicRangedEnemy could use its own pathfinder object
    private Tilemap wallTilemap;
    private List<Vector2Int> path;

    private bool lineOfSight = false;
    private bool targetDetected = false;
    private bool onScreen = false;

    private float lastDetectionTime;
    private float lastShotTime;
    private float lastReloadTime;
    private float ammo;

    void Start()
    {
        // Assign self rigidbody
        enemyRB = GetComponent<Rigidbody2D>();

        // Assign the part of the enemy that gets rotated with the enemy as it turns
        rotatedPart = transform.Find("Will Rotate");

        // Assigns playerObj to target automatically
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            target = playerObj.transform;
        }
        else
        {
            Debug.LogWarning("playerObj not found.");
        }

        // Assign camera instance
        cameraInstance = GameObject.FindAnyObjectByType<Camera>().GetComponent<Camera>();

        // Assign pathfinder
        pathfinder = GameObject.Find("Pathfinder").GetComponent<Pathfinder>();

        // Assign tilemap
        wallTilemap = GameObject.Find("Walls (Tilemap)").GetComponent<Tilemap>();

        // Load chambers
        ammo = chambers;
    }

    void Update()
    {
        // Direction and distance to target
        Vector2 targetDirection = ((Vector2)target.position - enemyRB.position).normalized;
        float targetDistance = Vector2.Distance(enemyRB.position, target.position);

        // Calculate if the enemy has an unobstructed line of sight to the target
        ContactFilter2D filter = new ContactFilter2D();
        filter.useTriggers = false;                                     // Don't detect triggers in the raycast
        filter.SetLayerMask(~(1 << LayerMask.NameToLayer("Enemy")));    // Don't detect self or other enemies in the raycast
        RaycastHit2D[] result = new RaycastHit2D[1];                    // This is where the first result gets stored
        Physics2D.Raycast(enemyRB.position, targetDirection, filter, result, targetDistance); // Cast the ray
        // For calculating if the player is on the enemy's "screen"
        float cameraTileWidth = cameraInstance.orthographicSize * cameraInstance.aspect * 2f;
        float cameraTileHeight = cameraInstance.orthographicSize * 2f;
        // If either lineOfSight or onScreen is false but is about to turn true, reset the reaction time delay
        if (!lineOfSight && result[0].transform == target || !onScreen && Mathf.Abs(target.position.x - enemyRB.position.x) < cameraTileWidth / 2f && Mathf.Abs(target.position.y - enemyRB.position.y) < cameraTileHeight / 2f)
        {
            lastDetectionTime = Time.time;
        }
        // If the raycast result is the player, then the line of sight is valid
        lineOfSight = result[0].transform == target;
        // If the player is on the enemy's "screen"
        onScreen = Mathf.Abs(target.position.x - enemyRB.position.x) < cameraTileWidth / 2f && Mathf.Abs(target.position.y - enemyRB.position.y) < cameraTileHeight / 2f;
        
        // If the target is already detected
        if (targetDetected)
        {
            // The target stays detected until it moves outside the persistent radius
            targetDetected = targetDistance < persistentRadius;
        }
        // If the target is not already detected
        else
        {
            // The target is detected when it can be seen and is within the detection radius 
            targetDetected = lineOfSight && targetDistance < detectionRadius;
            
            // Reset reaction time delay when the target is detected
            if (targetDetected)
            {
                lastDetectionTime = Time.time;
            }
        }

        // If the target is seen, the target is on sreen, the enemy had time to react,
        // Shoot() is not on cooldown, reloading is not on cooldown, and the enemy has ammo, shoot.
        if (targetDetected && lineOfSight && onScreen && Time.time > lastDetectionTime + reactionTime && Time.time > lastShotTime + cooldown && Time.time > lastReloadTime + reloadTime && ammo > 0)
        {
            Shoot();
            lastShotTime = Time.time;  // Reset cooldown
            ammo--;
        }

        // Reload when ammo runs out
        if (ammo == 0)
        {
            ammo = chambers;
            lastReloadTime = Time.time;  // Reset time needed to reload
        }
    }

    void FixedUpdate()
    {
        // If no target, don't do anything
        if (target == null) return;

        Vector2 targetDirection = ((Vector2)target.position - enemyRB.position).normalized;
        float targetDistance = Vector2.Distance(enemyRB.position, target.position);

        // Calculate a new path if the tilemap has had time to load in and the target is detected
        if (Time.fixedTime > 0 && targetDetected)
        {
            // Calculate a path from the enemy to the target
            path = pathfinder.FindPath(new Vector2Int(Convert.ToInt32(enemyRB.position.x - 0.5f), Convert.ToInt32(enemyRB.position.y - 0.5f)), new Vector2Int(Convert.ToInt32(target.position.x - 0.5f), Convert.ToInt32(target.position.y - 0.5f)), wallTilemap);
        }

        // The default direction is to not move
        Vector2 destination = enemyRB.position;

        // Move toward the target if the target is detected and the enemy is too far from the target
        if (targetDetected && targetDistance > farRange)
        {
            // If a path cannot be fonud, move directly toward the player
            destination = target.position;

            // If a path is found, move along the path
            if (path != null && path.Count > 0)
            {
                // Calculate where to move to based on the path
                destination = (Vector2)path[0] + new Vector2(0.5f, 0.5f);

                // Sometimes the current position of the enemy is part of the path. Use the second point of the path if that is the case.
                if (destination == enemyRB.position && path.Count >= 2)
                {
                    destination = (Vector2)path[1] + new Vector2(0.5f, 0.5f);
                }
            }
        }

        // Move away from nearby enemies by setting the direction to a sum of vectors
        // One vector toward the destination
        // One vector pointing away from each nearby enemy with a higher priority
        // Detect nearby enemies
        Collider2D[] nearbyEnemies = Physics2D.OverlapCircleAll(enemyRB.position, 1f, LayerMask.GetMask("Enemy"));
        // Initialize sum with the vector that points toward the destination
        Vector2 vectorSum = (Vector2)destination - enemyRB.position;
        // Maximum magnitude of 1
        if (vectorSum.magnitude > 1)
        {
            vectorSum = vectorSum.normalized;
        }
        // Add a vector that points away from each nearby enemy
        foreach (Collider2D enemy in nearbyEnemies)
        {
            // Only get out of the way from higher priority enemies
            // Priority is determined by .GetEntityId()
            if (enemy.gameObject.GetEntityId() > gameObject.GetEntityId())
            {
                // Create the vector that points away from the enemy
                Vector2 awayVector = enemyRB.position - (Vector2)enemy.transform.position;
                // Maximum magnitude of 1
                if (awayVector.magnitude > 1)
                {
                    awayVector = awayVector.normalized;
                }
                // The closer the enemies are to each other, the more they are repelled
                awayVector = awayVector.normalized * (1 - awayVector.magnitude);
                // Add the vector to the sum
                vectorSum += awayVector; 
            }
        }

        // Move
        enemyRB.MovePosition(Vector2.MoveTowards(enemyRB.position, enemyRB.position + vectorSum, moveSpeed * Time.fixedDeltaTime));

        // Move away from the target if the following 3 conditions are true:
        // - There is a valid line of sight
        // - The target is detected
        // - The enemy is too close to the target
        if (lineOfSight && targetDetected && targetDistance < closeRange)
        {
            enemyRB.MovePosition(Vector2.MoveTowards(enemyRB.position, target.position, -moveSpeed * Time.fixedDeltaTime));
        }

        // Face the target if it is detected
        if (targetDetected)
        {           
            float angle = CalculateAngle(targetDirection);
            rotatedPart.rotation = RotateBy(angle);
        }
    }

    void Shoot()
    {
        GameObject flare = Instantiate(flareObj, muzzle.position, muzzle.rotation);
        Destroy(flare, 0.1f);
        GameObject bullet = Instantiate(bulletObj, transform.position, muzzle.rotation);
        Bullet bulletScript = bullet.GetComponent<Bullet>();
        bulletScript.SetVelocity(-muzzle.up * bulletSpeed);
        bulletScript.SetDamage(bulletDamage);
        bulletScript.SetPiercing(1);
        bulletScript.SetPlayerBullet(false);

        bool soundInitialized = audioSource != null && shootSound != null;
        if (soundInitialized) { PlaySound(); }
    }

    //~(Helper Methods)~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~

    void PlaySound() => audioSource.PlayOneShot(shootSound);

    // Returns the angle made between <dir> and the positive x-axis, in degrees:
    float CalculateAngle(Vector3 dir) => Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
    // Returns a quaternion representing a rotation of <angle> degrees:
    Quaternion RotateBy(float angle) => Quaternion.Euler(0f, 0f, angle + 90f);
}
