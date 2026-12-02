namespace FileProcessing.Models;

public readonly record struct Customer(
    long Id,
    string Name,
    string Email,
    decimal Amount,
    DateOnly Date,
    string Status);
