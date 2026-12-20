#include "Engine.h"
#include "OpenGLRendererAPI.h"

namespace Lion
{
	void OpenGLRendererAPI::Init()
	{
		// Enable straight-alpha transparency for sprites.
		glEnable(GL_BLEND);
		glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
	}

	void OpenGLRendererAPI::SetViewport(int32 x, int32 y, uint32 width, uint32 height)
	{
		glViewport(x, y, static_cast<GLsizei>(width), static_cast<GLsizei>(height));
	}

	void OpenGLRendererAPI::SetClearColor(float32 red, float32 green, float32 blue, float32 alpha)
	{
		glClearColor(red, green, blue, alpha);
	}

	void OpenGLRendererAPI::Clear()
	{
		glClear(GL_COLOR_BUFFER_BIT);
	}

	void OpenGLRendererAPI::SetWireframe(bool enabled)
	{
		glPolygonMode(GL_FRONT_AND_BACK, enabled ? GL_LINE : GL_FILL);
		glLineWidth(enabled ? 2.0f : 1.0f);
	}

	void OpenGLRendererAPI::DrawIndexed(uint32 indexCount)
	{
		glDrawElements(GL_TRIANGLES, static_cast<GLsizei>(indexCount), GL_UNSIGNED_INT, nullptr);
	}

	void OpenGLRendererAPI::ReadFrame(uint32 width, uint32 height, std::vector<uint8>& pixels)
	{
		// The frame may have been composed in a post-processing target; what the player sees is the window's
		// own back buffer, so that is read regardless of the binding left behind. Alpha is not read: the back
		// buffer's alpha is whatever the last blend left there, not transparency.
		GLint readFramebuffer = 0;
		GLint packAlignment = 4;
		glGetIntegerv(GL_READ_FRAMEBUFFER_BINDING, &readFramebuffer);
		glGetIntegerv(GL_PACK_ALIGNMENT, &packAlignment);
		glBindFramebuffer(GL_READ_FRAMEBUFFER, 0);
		glReadBuffer(GL_BACK);
		glPixelStorei(GL_PACK_ALIGNMENT, 1);
		pixels.resize(static_cast<size_t>(width) * height * 3);
		glReadPixels(0, 0, static_cast<GLsizei>(width), static_cast<GLsizei>(height), GL_RGB, GL_UNSIGNED_BYTE, pixels.data());
		glPixelStorei(GL_PACK_ALIGNMENT, packAlignment);
		glBindFramebuffer(GL_READ_FRAMEBUFFER, static_cast<GLuint>(readFramebuffer));
	}
}
