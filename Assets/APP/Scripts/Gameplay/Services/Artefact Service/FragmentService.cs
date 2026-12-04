using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;
using VContainer.Unity;

public class FragmentService : IInitializable, IDisposable
{
    private readonly HashSet<ArtefactPieceStateMachine> registry = new();

    public event Action<float> OnProgressUpdate;
    public IEnumerable<ArtefactPieceStateMachine> GetAllPieces() => registry;

    public void Initialize() => ArtefactPieceStateMachine.OnCreated += Register;
    public void Dispose() => ArtefactPieceStateMachine.OnCreated -= Register;

    public void Register(ArtefactPieceStateMachine sm)
    {
        registry.Add(sm);
    }

    public float GetAssemblyProgress()
    {
        if (registry.Count == 0) return 0f;
        if (registry.Count == 1) return 1f;

        int connectedPieces = 0;

        foreach (var piece in registry)
        {
            bool isAttached = false;
            foreach (var socket in piece.sockets)
            {
                if (socket.isOccupied)
                {
                    isAttached = true;
                    break;
                }
            }

            if (isAttached)
            {
                connectedPieces++;
            }
        }

        float progress = (float)connectedPieces / registry.Count;

        return progress;
    }

    public void ProgressUpdate()
    {
        OnProgressUpdate?.Invoke(GetAssemblyProgress());
    }
    public bool IsAssemblyRequired => registry.Count > 1;
    public int GetPieceCount() => registry.Count;

    public ArtefactPieceStateMachine GetPieceById(string id)
    {
        foreach (var piece in registry)
        {
            if (piece.PieceId == id) return piece;
        }
        return null;
    }

    public ArtefactPieceStateMachine GetFirstAvailablePiece()
    {
        foreach (var piece in registry)
        {
            return piece;
        }
        return null;
    }

    public bool IsAllPiecesAssembled()
    {
        foreach (var piece in registry)
        {
            if (piece is IArtefactPart part)
            {
                if (part.CurrentState != ArtefactPieceState.Assembled)
                {
                    return false;
                }
            }
        }
        return true;
    }
}