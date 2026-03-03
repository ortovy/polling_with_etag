FROM node:22-alpine AS build
WORKDIR /app

# Copy package info
COPY package*.json ./
RUN npm install

# Copy source and build
COPY . .
RUN npm run build

# Serve with a simple static server since it's a POC, or just use Vite dev server
# Since user wants hot-reload or just dev server, we can run Vite dev server
# Alternatively, we can use 'serve' for production build.
# We'll use dev server here so we can see the app running and editing works
# Wait, let's just use Vite's dev server which exposes port 3000
EXPOSE 3000
CMD ["npm", "run", "dev"]
