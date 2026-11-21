# ClassTrack — Simple API Prototype

ClassTrack is a small ASP.NET Core API for teachers to create and manage homework for their groups. This version uses a simple in-memory list instead of a database.

## 1. What is included?

- Create, read, update, and delete homework.
- Three fixed tokens: Teacher A, Teacher B, and Administrator.
- Each teacher can manage only their own homework.
- Administrator can manage all homework.
- Basic validation for required fields and date format.
- A styled HTML greeting page.

This is a prototype for the assignment. It does not have real login, passwords, a database, student submissions, or progress calculations.

## 2. Files and what they do

There are only four important source files:

| File | Purpose |
|---|---|
| `Program.cs` | Starts the ASP.NET Core application and connects the controllers. |
| `Models/Homework.cs` | Describes what a homework item contains. It also has the input model. |
| `Controllers/HomeworkController.cs` | Contains all homework endpoints, mock-token checks, owner checks, and validation. |
| `Controllers/GreetingController.cs` | Returns the HTML greeting page. |

There are no database services, custom authentication classes, middleware, or extra packages in this simple version.

## 3. Run the project

You need the .NET 10 SDK.

Open a terminal in the folder containing `ClassTrack.sln`, then run:

```powershell
cd src/ClassTrack.Api
dotnet restore
dotnet run
```

The API runs at:

```text
http://localhost:5080
```

Open the greeting page:

```text
http://localhost:5080/api/v1/greeting
```

## 4. Mock users

Add this header to every homework request:

```http
Authorization: Bearer user-a-token
```

| User | Token | Permission |
|---|---|---|
| Teacher A | `user-a-token` | Can manage homework with owner ID `user-a`. |
| Teacher B | `user-b-token` | Can manage homework with owner ID `user-b`. |
| Administrator | `admin-token` | Can manage all homework. |

These tokens are fixed examples for the assignment. They are not real security or login.

## 5. Endpoints

| Method | Endpoint | What it does |
|---|---|---|
| GET | `/api/v1/greeting` | Opens the HTML greeting page. No token needed. |
| GET | `/api/v1/homework` | Gets the homework visible to the current user. |
| GET | `/api/v1/homework/{id}` | Gets one homework item. |
| POST | `/api/v1/homework` | Creates homework. |
| PUT | `/api/v1/homework/{id}` | Updates homework. |
| DELETE | `/api/v1/homework/{id}` | Deletes homework. |

All homework endpoints need one of the three tokens above.

## 6. Homework fields

When creating or updating homework, send these fields:

| Field | Meaning | Validation |
|---|---|---|
| `title` | Homework title | Required, 3–100 characters. |
| `description` | Instructions | Required, maximum 1000 characters. |
| `groupId` | Group receiving the homework | Required, maximum 50 characters. |
| `dueDate` | Homework deadline | Required, must be a valid date. |

The API sets `id` and `ownerId` itself. Do not send those fields in the request body.

## 7. Example request

Create homework using Postman:

- Method: `POST`
- URL: `http://localhost:5080/api/v1/homework`
- Header: `Authorization` = `Bearer user-a-token`
- Header: `Content-Type` = `application/json`
- Body: raw JSON

```json
{
  "title": "Graph Theory Exercises",
  "description": "Solve exercises 1 to 5.",
  "groupId": "group-cs-1",
  "dueDate": "2026-12-15T18:00:00+04:00"
}
```

The expected status is `201 Created`.

More ready-to-send requests are in `examples/requests.http`.

## 8. How authorization works

The code reads the `Authorization` header and checks the token:

- `user-a-token` means Teacher A (`user-a`).
- `user-b-token` means Teacher B (`user-b`).
- `admin-token` means Administrator.
- Any other token, or no token, returns `401 Unauthorized`.

When a teacher requests a homework item, the API checks whether its `OwnerId` matches that teacher. If it does not match, the API returns `404 Not Found`. The administrator skips this owner check.

## 9. Mock data

The project starts with four homework records:

- `hw-1001` and `hw-1002` belong to Teacher A.
- `hw-1003` and `hw-1004` belong to Teacher B.
- `hw-9999` does not exist and can be used to test a 404 response.

All data is stored in a static in-memory list. Creating, updating, or deleting data changes the list while the API is running. Restarting the API restores the four original records.

## 10. Test with Postman

The project includes a Postman collection with ready-to-use requests **and test scripts**:

```text
postman/ClassTrack_Simple.postman_collection.json
```

To use it:

1. Start the API with `dotnet run`.
2. Open Postman and click **Import**.
3. Select `postman/ClassTrack_Simple.postman_collection.json`.
4. Open the imported **ClassTrack — Simple API** collection.
5. Send the requests in order. The collection is grouped into Greeting, Authentication and access, Homework CRUD, and Validation.

The collection's test scripts automatically check expected status codes and some response values. For example, they check that Teacher A sees only their own homework and that a missing title returns `400 Bad Request`.

Run these CRUD requests in order: **Create homework**, **Read the homework created above**, **Update the homework created above**, and **Delete the homework created above**. The Create request's test script saves the new homework ID in a collection variable, and the next three requests use that ID automatically.

The collection uses the `http://localhost:5080` base URL and the three mock tokens listed above. You can change these in the collection's **Variables** tab if needed.

You can also use the plain HTTP examples in `examples/requests.http` if you prefer testing inside Visual Studio Code.

## 11. Response examples

A successful response looks like:

```json
{
  "success": true,
  "message": "Homework retrieved successfully.",
  "data": {
    "id": "hw-1001",
    "title": "Introduction to Algorithms"
  }
}
```

An error response looks like:

```json
{
  "success": false,
  "error": {
    "code": "NOT_FOUND",
    "message": "Homework was not found."
  }
}
```

Validation errors also have a `details` list showing which field is wrong.
