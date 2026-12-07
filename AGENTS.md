# AI Agent Project Instructions

You must follow the coding standards and naming conventions defined in this file throughout the entire project.

## Mandatory Rules

1. Read and follow these instructions before starting any new task.
2. Apply the same naming conventions in every new chat and coding session.
3. Follow .NET 10 (with C# 10+ compatible syntax) and ASP.NET Core Web API standards.
4. Follow SOLID principles and clean architecture practices.
5. Maintain consistency with the existing project structure and coding patterns.
6. Never introduce a new naming convention without discussing it first.
7. Before modifying existing code, inspect the related classes and follow their established patterns.
8. Do not duplicate existing functionality.
9. Keep code readable, reusable, maintainable, and properly separated by responsibility.
10. If any requirement conflicts with these instructions, ask for clarification before proceeding.

## API Design & Architecture Rules

1. Use generic `ApiResponse<T>` (`Success`, `Data`, `Error`) for all API responses.
2. Handle business rule violations and validation errors properly; never expose unhandled exceptions or internal details to API consumers.
3. Maintain centralized exception handling for unexpected exceptions.
4. Use the reusable `PaginationDto` (`Search`, `SortBy`, `IsDescending`, `Skip`, `Take`) for query endpoints.
5. Inherit from `PaginationDto` wherever DTOs require searching, sorting, and pagination.
6. Use `PagedResultDto<T>` (`TotalCount`, `Items`) for paginated responses, calculating `TotalCount` before applying pagination.
7. Replace service methods having more than 3 parameters with dedicated request DTOs wherever appropriate.
8. Follow consistent naming conventions and the existing Clean Architecture structure.
9. Avoid code duplication and unnecessary dependencies.

**Important:** These rules are permanent project-level instructions, not just instructions for the current conversation. Apply them to every future task within this project.