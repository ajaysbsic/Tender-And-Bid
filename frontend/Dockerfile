# Multi-stage build for TABMS Angular 18 Frontend (Dark Theme SPA)
# Stage 1: Build Node environment
FROM node:20-alpine AS build

WORKDIR /app

# Copy package.json and package-lock.json
COPY frontend/package*.json ./

# Install dependencies
RUN npm ci

# Copy application source
COPY frontend/ .

# Build Angular application
RUN npm run build:prod

# Stage 2: Nginx runtime
FROM nginx:latest

# Copy built application to Nginx
COPY --from=build /app/dist/tabms-client /usr/share/nginx/html

# Copy Nginx configuration for SPA routing
COPY frontend/nginx.conf /etc/nginx/conf.d/default.conf

# Expose port
EXPOSE 80

# Health check
HEALTHCHECK --interval=30s --timeout=5s --start-period=10s --retries=3 \
    CMD wget -q -O- http://localhost/ > /dev/null 2>&1 || exit 1

# Start Nginx
CMD ["nginx", "-g", "daemon off;"]
