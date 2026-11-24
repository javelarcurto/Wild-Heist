#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using System.Reflection;

public static class ItemWeightSystemTests
{
    [MenuItem("Wild Heist/Tests/Run Weight System Audit & Tests")]
    public static void RunAllTests()
    {
        int passed = 0;
        int failed = 0;

        void Assert(bool condition, string testName, string errorDetails = "")
        {
            if (condition)
            {
                Debug.Log($"<color=green>[PASS]</color> {testName}");
                passed++;
            }
            else
            {
                Debug.LogError($"<color=red>[FAIL]</color> {testName}: {errorDetails}");
                failed++;
            }
        }

        Debug.Log("================ STARTING WEIGHT SYSTEM AUDIT & TESTS ================");

        // Test 1: Single source of truth for items
        {
            var statueData = AssetDatabase.LoadAssetAtPath<LootData>("Assets/Data/Loot/Statue 01.asset");
            Assert(statueData != null, "Statue 01 data asset exists");
            if (statueData != null)
            {
                Assert(Mathf.Approximately(statueData.Weight, 5f), "Statue 01 weight is 5 (intended heavy item for Tamandua)", $"Current: {statueData.Weight}");
            }

            var baseballBat = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Items/BaseballBat.asset");
            Assert(baseballBat != null, "BaseballBat item definition exists");
            if (baseballBat != null)
            {
                Assert(baseballBat.Weight >= 0.1f, "ItemDefinition has authoritative Weight field", $"Weight: {baseballBat.Weight}");
            }

            // Verify Carryable reads from TreasureItemData
            GameObject tempObj = new GameObject("TestTreasure");
            var netObj = tempObj.AddComponent<Unity.Netcode.NetworkObject>();
            var carryable = tempObj.AddComponent<Carryable>();
            var treasure = tempObj.AddComponent<LootObject>();
            
            // Set private itemData via reflection or InitializeServer simulation
            var prop = typeof(LootObject).GetField("itemData", BindingFlags.NonPublic | BindingFlags.Instance);
            if (prop != null && statueData != null)
                prop.SetValue(treasure, statueData);

            Assert(Mathf.Approximately(carryable.GetWeight(), 5f), "Carryable.GetWeight() delegates directly to TreasureItemData.Weight", $"Got: {carryable.GetWeight()}");
            Assert(carryable.PickupWeightRequirement == 5, "Carryable.PickupWeightRequirement property matches GetWeight() rounded", $"Got: {carryable.PickupWeightRequirement}");

            Object.DestroyImmediate(tempObj);
        }

        // Test 2: Character Carry Capacities
        {
            GameObject playerObj = new GameObject("TestPlayer");
            var pc = playerObj.AddComponent<PlayerController>();

            var field = typeof(PlayerController).GetField("carryCapacity", BindingFlags.NonPublic | BindingFlags.Instance);

            // 1. Tamandua (5)
            field.SetValue(pc, 5);
            Assert(pc.CarryCapacity == 5, "Tamandua capacity is 5");
            Assert(pc.CanCarry(5f), "Tamandua can carry heavy item (weight 5)");
            Assert(pc.CanCarry(3f), "Tamandua can carry intermediate item (weight 3)");
            Assert(pc.CanCarry(1f), "Tamandua can carry light item (weight 1)");
            Assert(!pc.CanCarry(10f), "Tamandua cannot carry item exceeding capacity (weight 10)");

            // 2. Onca (3)
            field.SetValue(pc, 3);
            Assert(pc.CarryCapacity == 3, "Onca capacity is 3");
            Assert(!pc.CanCarry(5f), "Onca cannot carry heavy item (weight 5)");
            Assert(pc.CanCarry(3f), "Onca can carry intermediate item (weight 3)");
            Assert(pc.CanCarry(1f), "Onca can carry light item (weight 1)");

            // 3. Cuica (2)
            field.SetValue(pc, 2);
            Assert(pc.CarryCapacity == 2, "Cuica capacity is 2");
            Assert(!pc.CanCarry(5f), "Cuica cannot carry heavy item (weight 5)");
            Assert(!pc.CanCarry(3f), "Cuica cannot carry intermediate item (weight 3)");
            Assert(pc.CanCarry(2f), "Cuica can carry light item (weight 2)");
            Assert(pc.CanCarry(0.5f), "Cuica can carry very light item (weight 0.5)");

            // 4. Parrot (0)
            field.SetValue(pc, 0);
            Assert(pc.CarryCapacity == 0, "Parrot capacity is 0");
            Assert(!pc.CanCarry(0.5f), "Parrot cannot carry even 0.5 weight item");
            Assert(!pc.CanCarry(1f), "Parrot cannot carry 1 weight item");
            Assert(!pc.CanCarry(5f), "Parrot cannot carry 5 weight item");

            Object.DestroyImmediate(playerObj);
        }

        // Test 3: Total Carried Weight & Inventory Calculation
        {
            GameObject playerObj = new GameObject("TestPlayerWithInv");
            var pc = playerObj.AddComponent<PlayerController>();
            var inv = playerObj.AddComponent<PlayerInventory>();
            var carry = playerObj.AddComponent<PlayerCarry>();

            var field = typeof(PlayerController).GetField("carryCapacity", BindingFlags.NonPublic | BindingFlags.Instance);
            field.SetValue(pc, 5);

            Assert(pc.GetInventoryWeight() == 0f, "Empty inventory has 0 weight");
            Assert(pc.GetTotalCarriedWeight() == 0f, "Player with nothing carried has 0 total weight");
            Assert(Mathf.Approximately(pc.GetCarriedItemWeightModifier(), 1f), "Speed modifier is 1.0 when not carrying weight");

            Object.DestroyImmediate(playerObj);
        }

        // Test 4: Prefab Configuration Verification
        {
            var anteaterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Players/AnteaterPrefab.prefab");
            var jaguarPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Players/JaguarPrefab.prefab");
            var opossumPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Players/OpossumPrefab.prefab");
            var parrotPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Players/ParrotPrefab.prefab");

            Assert(anteaterPrefab.GetComponent<PlayerController>().CarryCapacity == 5, "AnteaterPrefab has CarryCapacity == 5");
            Assert(jaguarPrefab.GetComponent<PlayerController>().CarryCapacity == 3, "JaguarPrefab has CarryCapacity == 3");
            Assert(opossumPrefab.GetComponent<PlayerController>().CarryCapacity == 2, "OpossumPrefab has CarryCapacity == 2");
            Assert(parrotPrefab.GetComponent<PlayerController>().CarryCapacity == 0, "ParrotPrefab has CarryCapacity == 0");
        }

        Debug.Log($"================ TESTS FINISHED: {passed} PASSED, {failed} FAILED ================");
    }
}
#endif
