/*******************************************************
* Script:      ZombieController.cs
* Author(s):   Alexander Art, Nicholas Johnson
* 
* Description:
*    Implements behavior for a zombie.
*    Note that hit logic is controlled by DamageZone.cs, not this!
*******************************************************/

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public class ZombieController : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField, Tooltip("Distance moved per frame in meters per second.")]
    private float moveSpeed = 2f;
    [SerializeField, Tooltip("Distance the target can be detected when there is a clear line of sight.")]
    private float detectionRadius = 12f;
    [SerializeField, Tooltip("Distance the target will remain detected.")]
    private float persistentRadius = 20f;

    private Rigidbody2D zombieRB;
    private Animator zombieAnimator;
    private Transform target; // The player is the zombie's target and this gets assigned automatically

    private Pathfinder pathfinder; // Alternative implementation: each ZombieController could use its own pathfinder object
    private Tilemap wallTilemap;

    [Header("Audio")]
    [SerializeField, Tooltip("Where sound is played.")]
    private AudioSource audioSource;

    private bool lineOfSight = false;
    private bool targetDetected = false;
    private bool defeated = false;

    private List<Vector2Int> path;

    void Start()
    {
        // Assign self rigidbody
        zombieRB = GetComponent<Rigidbody2D>();
        
        // Assign self animator
        zombieAnimator = GetComponent<Animator>();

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

        // Assign pathfinder
        pathfinder = GameObject.Find("Pathfinder").GetComponent<Pathfinder>();

        // Assign tilemap
        wallTilemap = GameObject.Find("Walls (Tilemap)").GetComponent<Tilemap>();
    }

    void Update()
    {
        // If the zombie has already been defeated, don't do anything
        if (defeated) return;

        // Direction and distance to target
        Vector2 targetDirection = ((Vector2)target.position - zombieRB.position).normalized;
        float targetDistance = Vector2.Distance(zombieRB.position, target.position);

        // Calculate if the enemy has an unobstructed line of sight to the target
        ContactFilter2D filter = new ContactFilter2D();
        filter.useTriggers = false;                                     // Don't detect triggers in the raycast
        filter.SetLayerMask(~(1 << LayerMask.NameToLayer("Enemy")));    // Don't detect self or other enemies in the raycast
        RaycastHit2D[] result = new RaycastHit2D[1];                    // This is where the first result gets stored
        Physics2D.Raycast(zombieRB.position, targetDirection, filter, result, targetDistance); // Cast the ray
        // If the raycast result is the player, then the line of sight is valid
        lineOfSight = result[0].transform == target;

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
        }
    }

    void FixedUpdate()
    {
        // If the zombie has already been defeated, don't do anything
        if (defeated) return;

        // If no target, don't do anything
        if (target == null) return;

        // Direction of target
        Vector2 targetDirection = ((Vector2)target.position - zombieRB.position).normalized;

        // A new path should be calculated if the following 3 conditions are true:
        // - The tilemap has had time to load in
        // - The path is null, the path has a length of 0, or the zombie has reached the first point along the path
        // - The target is detected
        if (Time.fixedTime > 0 && (path == null || path.Count == 0 || zombieRB.position == (Vector2)path[0] + new Vector2(0.5f, 0.5f)) && targetDetected)
        {
            // Calculate a path from the zombie to the target
            path = pathfinder.FindPath(new Vector2Int(Convert.ToInt32(zombieRB.position.x - 0.5f), Convert.ToInt32(zombieRB.position.y - 0.5f)), new Vector2Int(Convert.ToInt32(target.position.x - 0.5f), Convert.ToInt32(target.position.y - 0.5f)), wallTilemap);
        }

        // The default direction to move in is directly toward the player
        Vector2 destination = target.position;
        
        // If a path is found and the zombie has not reached its target, move along the path
        if (path != null && path.Count > 0)
        {
            // Calculate where to move to based on the path
            destination = (Vector2)path[0] + new Vector2(0.5f, 0.5f);

            // Sometimes the current position of the zombie is part of the path. Use the second point of the path if that is the case.
            if (destination == zombieRB.position && path.Count >= 2)
            {
                destination = (Vector2)path[1] + new Vector2(0.5f, 0.5f);
            }

            // If very close to the target, go to the target's position
            if (Vector2.Distance(zombieRB.position, target.position) < 1.0f)
            {
                destination = target.position;
            }
        }

        // Move away from nearby enemies by setting the direction to a sum of vectors
        // One vector toward the destination
        // One vector pointing away from each nearby enemy with a higher priority
        // Detect nearby enemies
        Collider2D[] nearbyEnemies = Physics2D.OverlapCircleAll(zombieRB.position, 1f, LayerMask.GetMask("Enemy"));
        // Initialize sum with the vector that points toward the destination
        Vector2 vectorSum = (Vector2)destination - zombieRB.position;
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
                Vector2 awayVector = zombieRB.position - (Vector2)enemy.transform.position;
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

        // Move and face the target if the target is detected
        if (targetDetected)
        {
            // Move
            zombieRB.MovePosition(Vector2.MoveTowards(zombieRB.position, zombieRB.position + vectorSum, moveSpeed * Time.fixedDeltaTime));

            // Face the target
            // TODO: This might look better if it faced the direction it moves instead of being always toward the player
            if (Mathf.Abs(targetDirection.x) > Mathf.Abs(targetDirection.y))
            {
                zombieAnimator.SetInteger("x", Mathf.RoundToInt(Mathf.Sign(targetDirection.x)));
                zombieAnimator.SetInteger("y", 0);
            }
            else
            {
                zombieAnimator.SetInteger("x", 0);
                zombieAnimator.SetInteger("y", Mathf.RoundToInt(Mathf.Sign(targetDirection.y)));
            }
        }
    }

    // This function is called when the zombie is defeated
    public void Defeated()
    {
        // Stop the zombieController logic
        defeated = true;
        // Activate the zombie defeated animation
        zombieAnimator.SetBool("defeated", true);
        // Make the inanimate zombie harmless and remove collision
        GameObject.Destroy(GetComponentInChildren<DamageZone>());
        GameObject.Destroy(GetComponent<Collider2D>());
    }
    
    //~(Helper Methods)~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~

    //void PlaySound(AudioClip sound) => audioSource.PlayOneShot(sound); // Change this to whatever sound the zombie needs to make

    // Returns the angle made between <dir> and the positive x-axis, in degrees:
    float CalculateAngle(Vector3 dir) => Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
    // Returns a quaternion representing a rotation of <angle> degrees:
    Quaternion RotateBy(float angle) => Quaternion.Euler(0f, 0f, angle + 90f);
}
