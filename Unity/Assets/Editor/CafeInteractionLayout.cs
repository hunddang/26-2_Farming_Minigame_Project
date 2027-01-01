using System.Linq;
using NightCafe;
using UnityEditor;
using UnityEngine;

internal static class CafeInteractionLayout
{
    // Grid sizes and occupied/access cells are from the supplied cafe-map room plans.
    private const int Security = 8, Lobby = 9, Counter = 13;
    private static readonly Vector2 SecurityCell = Vector2.one;
    private static readonly Vector2 LobbyCell = new(13f / 14f, 9f / 10f);
    private static readonly Vector2 CounterCell = new(14f / 15f, 9f / 10f);

    internal static void Apply(NightGame game)
    {
        var world = game.world;
        var content = Object.FindFirstObjectByType<NightContent>();
        var storage = world.transform.Find("Item Storage");
        var monitor = world.Interactables.Single(item => item.kind == InteractionKind.Camera);
        Place(monitor, Security, SecurityCell, 3, .25f, 2, 2);
        Place(storage.Find("감시실 책상 서랍").GetComponent<CafeInteractable>(), Security, SecurityCell, 1.5f, 1, 1, 2);

        var board = content.menuBoard;
        Place(board, Lobby, LobbyCell, 7.5f, 1, 7, 2);
        Move(content.menuSurface.transform, board.transform.position);
        Resize(content.menuSurface, new Vector2(2 * LobbyCell.x, .8f), 5);
        Move(content.menuAnomaly.transform, board.transform.position);
        Resize(content.menuAnomaly, content.menuSurface.size, 6);
        content.menuAnomaly.enabled = false;
        content.menuWriting.gameObject.SetActive(false);
        content.menuSmear.SetActive(false);

        var note = content.menuTasks.Single(item => item.kind == InteractionKind.Inspect);
        Place(note, Lobby, LobbyCell, 9, 1, 8, 2);
        var finalBoard = game.story.Find(StoryAction.FinalMenu);
        Place(finalBoard, Lobby, LobbyCell, 7.5f, 1, 7, 2);

        var fixtures = world.transform.Find("Counter/Furniture");
        Move(fixtures.Find("Back bar"), Cell(Counter, CounterCell, 9, 0));
        FitFixture(fixtures.Find("Back bar"), new Vector2(11 * CounterCell.x, CounterCell.y), 5);

        var sink = fixtures.Find("Sink unit");
        Move(sink, Cell(Counter, CounterCell, 14, 2));
        FitFixture(sink, new Vector2(CounterCell.x, 3 * CounterCell.y), 5);
        var sinkTask = content.menuTasks.Single(item => item.nightAction == NightAction.Sink);
        Place(sinkTask, Counter, CounterCell, 14, 2, 13, 2);
        foreach (var duplicate in sinkTask.GetComponentsInChildren<SpriteRenderer>(true)) duplicate.enabled = false;
        sinkTask.ConfigureMarker(sink.GetComponent<SpriteRenderer>());

        var warmer = content.menuTasks.Single(item => item.nightAction == NightAction.Warmer);
        Place(warmer, Counter, CounterCell, 12, 0, 12, 1);
        Resize(warmer.GetComponentInChildren<SpriteRenderer>(), new Vector2(.78f, .7f), 7);
        Place(storage.Find("컵·행주 선반").GetComponent<CafeInteractable>(), Counter, CounterCell, 5.5f, 0, 5, 1);
        Place(storage.Find("카운터 냉장고").GetComponent<CafeInteractable>(), Counter, CounterCell, 3, 0, 3, 1);
        Place(storage.Find("재료 선반").GetComponent<CafeInteractable>(), Counter, CounterCell, 9, 0, 9, 1);

        var microwave = world.Interactables.Single(item => item.nightAction == NightAction.Microwave);
        Place(microwave, Counter, CounterCell, 11, 0, 11, 1);
        var oven = microwave.GetComponent<SpriteRenderer>();
        oven.sprite = CafeSceneAuthoring.Sprite("microwave");
        oven.color = Color.white;
        Resize(oven, new Vector2(.86f, .62f), 7);
        microwave.ConfigureMarker(oven);

        var recipe = world.Interactables.Single(item => item.kind == InteractionKind.Recipe);
        Place(recipe, Counter, CounterCell, 10, 0, 9, 1);
        var paper = recipe.GetComponent<SpriteRenderer>();
        paper.sprite = CafeSceneAuthoring.Sprite("recipe");
        paper.color = Color.white;
        Resize(paper, new Vector2(.45f, .53f), 7);
        recipe.ConfigureMarker(paper);

        PrefabUtility.RecordPrefabInstancePropertyModifications(microwave);
        PrefabUtility.RecordPrefabInstancePropertyModifications(recipe);
    }

    private static Vector2 Cell(int room, Vector2 size, float column, float row) =>
        CafeWorld.PlanPoint(room, (column + .5f) * size.x, (row + .5f) * size.y);

    private static void Place(CafeInteractable item, int room, Vector2 size, float x, float y, int accessX, int accessY)
    {
        Move(item.transform, Cell(room, size, x, y));
        item.ConfigureAccessTile(Cell(room, size, accessX, accessY), size);
        PrefabUtility.RecordPrefabInstancePropertyModifications(item);
    }

    private static void Move(Transform target, Vector2 position)
    {
        target.position = new Vector3(position.x, position.y, target.position.z);
        PrefabUtility.RecordPrefabInstancePropertyModifications(target);
    }

    private static void FitFixture(Transform fixture, Vector2 size, int order)
    {
        Resize(fixture.GetComponent<SpriteRenderer>(), size, order);
        var obstacle = fixture.GetComponent<BoxCollider2D>();
        obstacle.size = size;
        obstacle.offset = Vector2.zero;
        PrefabUtility.RecordPrefabInstancePropertyModifications(obstacle);
    }

    private static void Resize(SpriteRenderer sprite, Vector2 size, int order)
    {
        sprite.size = size;
        sprite.sortingOrder = order;
        PrefabUtility.RecordPrefabInstancePropertyModifications(sprite);
    }
}
