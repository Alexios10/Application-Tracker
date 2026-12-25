import { describe, it, expect, vi, afterEach } from "vitest";
import { fireEvent, render, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import ForgotPasswordPage from "./ForgotPasswordPage";

describe("ForgotPasswordPage", () => {
  afterEach(() => vi.unstubAllGlobals());

  it("shows the message from the backend when there are too many attempts", async () => {
    const message = "For mange forsøk. Vent noen minutter og prøv igjen.";
    vi.stubGlobal(
      "fetch",
      vi.fn().mockResolvedValue(
        new Response(JSON.stringify({ error: message }), { status: 429 }),
      ),
    );

    const { container } = render(
      <MemoryRouter>
        <ForgotPasswordPage />
      </MemoryRouter>,
    );
    fireEvent.submit(container.querySelector("form")!);

    expect(await screen.findByText(message)).toBeInTheDocument();
  });
});
